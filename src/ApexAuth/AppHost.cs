using System.Security.Cryptography;
using ApexAuth.Core.Vault;
using ApexAuth.Platform;
using ApexAuth.Services;
using ApexAuth.Views;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth;

public enum ToastKind { Info, Success, Error }

// Owns every long-lived object. Views receive this instance; nothing else is global.
public sealed class AppHost
{
    private const int WindowWidth = 400;
    private const int WindowHeight = 640;
    private const int PlainIoError = unchecked((int)0x80131620);

    private readonly DispatcherQueue _ui = DispatcherQueue.GetForCurrentThread();
    private readonly SemaphoreSlim _vaultGate = new(1, 1);
    private readonly SemaphoreSlim _dialogGate = new(1, 1);
    private readonly SessionWatcher _session;
    private readonly TrayIcon _tray;
    private VaultView? _vaultView;
    private ContentDialog? _dialog;
    private int _lockCount;
    private bool _lockPending;
    private bool _exiting;

    public VaultService Vault { get; }
    public SettingsService Settings { get; }
    public ThemeService Theme { get; }
    public SecureClipboard Clipboard { get; }
    public AutoLock AutoLock { get; }
    public MainWindow Window { get; }
    public UnlockBackoff Backoff { get; } = new();
    // Separate, so a mistyped backup password doesn't hold up unlocking.
    public UnlockBackoff ImportBackoff { get; } = new();

    public AppHost()
    {
        Settings = new SettingsService(AppEnvironment.DataDirectory);
        Settings.Load();
        Vault = new VaultService(AppEnvironment.DataDirectory);
        Theme = new ThemeService(Settings);
        Clipboard = new SecureClipboard();
        AutoLock = new AutoLock(Settings);
        Window = new MainWindow();
        Theme.Attach(Window, Window.ContentRoot);
        NativeWindow.Configure(Window, WindowWidth, WindowHeight);
        NativeWindow.SetIcon(Window, Theme.Accent);
        _tray = new TrayIcon(Theme.Accent);
        _session = new SessionWatcher(Window);
    }

    public nint Hwnd => NativeWindow.Handle(Window);

    public void Start()
    {
        Window.HideRequested += HideToTray;
        Window.BackRequested += GoBack;
        Theme.Changed += () =>
        {
            _tray.SetAccent(Theme.Accent);
            NativeWindow.SetIcon(Window, Theme.Accent);
        };
        AutoLock.Attach(Window.ContentRoot);
        AutoLock.Elapsed += LockVault;
        _tray.ShowRequested += ShowFromTray;
        _tray.LockRequested += LockVault;
        _tray.ExitRequested += Exit;
        _session.SessionEnding += () => OnUi(LockVault);
        SingleInstance.ShowRequested += () => _ui.TryEnqueue(ShowFromTray);
        ShowLock();
        ShowFromTray();
    }

    // Navigation

    public void ShowLock()
    {
        _vaultView?.SetActive(false);
        _vaultView = null;
        _tray.CanLock = false;
        AutoLock.Stop();
        Window.Show(new LockView(this), 14);
    }

    public void ShowVault()
    {
        if (Vault.State != VaultState.Unlocked) { ShowLock(); return; }
        _tray.CanLock = true;
        AutoLock.Start();
        _vaultView ??= new VaultView(this);
        Window.Show(_vaultView, 14);
        SyncActivity();
    }

    public void ShowSettings()
    {
        Window.Show(new SettingsView(this), 24);
        SyncActivity();
    }

    // Wipes the vault, clears the clipboard if it holds our code, returns to the lock view. Does not raise a hidden window.
    // The vault goes first: Windows may freeze or end the process straight after it announces the end of a session. Safe to repeat.
    public void LockVault()
    {
        if (_exiting) return;
        _lockCount++;
        if (_vaultGate.Wait(0))
        {
            try { Vault.Lock(); }
            finally { _vaultGate.Release(); }
        }
        else
        {
            _lockPending = true;
        }
        Clipboard.ClearIfOurs();
        _dialog?.Hide();
        ShowLock();
    }

    public void HideToTray()
    {
        // An open dialog may show a secret, and whoever opens the window next hasn't confirmed who they are.
        _dialog?.Hide();
        NativeWindow.Hide(Window);
        SyncActivity();
    }

    public void ShowFromTray()
    {
        if (_exiting) return;
        var opening = !NativeWindow.IsVisible(Window);
        if (opening) NativeWindow.PlaceNearTray(Window);
        NativeWindow.ShowAndFocus(Window);
        if (!opening) return;
        Window.PlayEntrance();
        SyncActivity();
        (Window.View as LockView)?.OnWindowOpened();
    }

    public void Exit()
    {
        if (_exiting) return;
        LockVault();
        _exiting = true;
        NativeWindow.Hide(Window);
        _ = FinishExitAsync();
    }

    private async Task FinishExitAsync()
    {
        // Lets a running save or export finish. The gate is never released, so nothing can start after this.
        await _vaultGate.WaitAsync();
        try
        {
            _session.Dispose();
            _tray.Dispose();
            Clipboard.Dispose();
            Vault.Dispose();
            Window.AllowClose = true;
            Window.Close();
        }
        finally
        {
            Application.Current.Exit();
        }
    }

    // Called after an unhandled exception. False when even locking fails, and the process should end.
    public bool TryRecover()
    {
        try
        {
            LockVault();
            Toast("Something went wrong, so ApexAuth locked itself. Your accounts are safe.", ToastKind.Error);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void GoBack()
    {
        if (Window.View is SettingsView) ShowVault();
        else if (Window.View is not VaultView view || !view.ClearSearch()) HideToTray();
    }

    // Codes only refresh while they can be seen.
    private void SyncActivity() =>
        _vaultView?.SetActive(Window.View == _vaultView && NativeWindow.IsVisible(Window));

    private void OnUi(Action action)
    {
        if (_ui.HasThreadAccess) action();
        else _ui.TryEnqueue(() => action());
    }

    // Vault work

    // The vault isn't thread-safe and its KDFs are slow, so every operation runs here: one at a time, off the UI thread.
    // Throws VaultLockedException if the app was locked meanwhile, so callers never carry on with a locked vault.
    public async Task<T> RunVaultAsync<T>(Func<VaultService, T> work)
    {
        await _vaultGate.WaitAsync();
        try
        {
            var result = await Task.Run(() => work(Vault));
            if (_lockPending) throw new VaultLockedException();
            return result;
        }
        finally
        {
            if (_lockPending)
            {
                _lockPending = false;
                Vault.Lock();
                if (!_exiting) ShowLock();
            }
            _vaultGate.Release();
        }
    }

    public Task RunVaultAsync(Action<VaultService> work) => RunVaultAsync(vault => { work(vault); return true; });

    // Saves a change. On failure the user is told that it wasn't saved.
    public async Task<bool> TrySaveAsync(Action<VaultService> change)
    {
        try
        {
            await RunVaultAsync(change);
            return true;
        }
        catch (VaultLockedException)
        {
            return false;
        }
        catch (Exception ex)
        {
            Toast($"The change wasn't saved. {Describe(ex)}", ToastKind.Error);
            return false;
        }
    }

    // Runs work that checks a password. Null on success, otherwise a message for the user.
    // Failures count towards the master password's back-off unless another one is given.
    public async Task<string?> AttemptAsync(Action<VaultService> work, UnlockBackoff? backoff = null)
    {
        backoff ??= Backoff;
        if (backoff.RemainingSeconds is > 0 and var wait) return $"Too many tries. Wait {wait} s and try again.";
        try
        {
            await RunVaultAsync(work);
            backoff.Reset();
            return null;
        }
        catch (Exception ex)
        {
            if (ex is WrongPasswordException) backoff.AddFailure();
            return Describe(ex);
        }
    }

    // Asks for Windows Hello when it's on, otherwise (or when that fails) for the master password.
    public async Task<bool> ConfirmIdentityAsync(string title, string message)
    {
        var session = _lockCount;
        if (Vault.HasQuickUnlock)
        {
            var signature = await WindowsHello.SignAsync(Vault.QuickUnlockChallenge, Hwnd);
            if (session != _lockCount) return false;
            if (signature is not null)
            {
                try
                {
                    if (await RunVaultAsync(vault => vault.VerifySignature(signature))) return session == _lockCount;
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(signature);
                }
            }
        }
        return await ConfirmMasterPasswordAsync(title, message, "Continue") && session == _lockCount;
    }

    public async Task<bool> ConfirmMasterPasswordAsync(string title, string message, string confirmText) =>
        await ShowDialogAsync(PasswordDialog.Existing(title, message, confirmText, password => AttemptAsync(vault =>
        {
            if (!vault.VerifyPassword(password)) throw new WrongPasswordException();
        }))) == ContentDialogResult.Primary;

    // Entry point for asynchronous event handlers.
    public void Run(Func<Task> work) => _ = RunSafelyAsync(work);

    private async Task RunSafelyAsync(Func<Task> work)
    {
        try { await work(); }
        catch (VaultLockedException) { }
        catch (Exception ex) { Toast(Describe(ex), ToastKind.Error); }
    }

    public static string Describe(Exception ex) => ex switch
    {
        WrongPasswordException or VaultCorruptException => ex.Message,
        VaultLockedException => "ApexAuth is locked. Unlock it and try again.",
        UnauthorizedAccessException => "Windows blocked access to the file. Check its permissions and try again.",
        // Raised by our own code, with a message for the user. Windows errors carry their own codes and wording.
        IOException { HResult: PlainIoError } => ex.Message,
        IOException => "The file couldn't be read or written. Check the disk and try again.",
        OutOfMemoryException => "There isn't enough free memory. Close some apps and try again.",
        _ => "Something went wrong. Try again."
    };

    // Messages and dialogs

    public void Toast(string message, ToastKind kind = ToastKind.Info) => Window.ShowToast(message, kind);

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, bool destructive, string cancelText = "Cancel")
    {
        var resources = Application.Current.Resources;
        var dialog = new ContentDialog
        {
            Style = (Style)resources["ApexDialog"],
            Title = title,
            Content = new TextBlock { Text = message, Style = (Style)resources["ApexBodyText"], TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = confirmText,
            CloseButtonText = cancelText,
            DefaultButton = destructive ? ContentDialogButton.None : ContentDialogButton.Primary
        };
        if (destructive) dialog.PrimaryButtonStyle = (Style)resources["ApexDangerButton"];
        return await ShowDialogAsync(dialog) == ContentDialogResult.Primary;
    }

    // Null when cancelled.
    public async Task<string?> AskPasswordAsync(string title, string message, bool isNew)
    {
        string? result = null;
        Task<string?> Accept(string password)
        {
            result = password;
            return Task.FromResult<string?>(null);
        }
        var dialog = isNew
            ? PasswordDialog.New(title, message, "Continue", Accept)
            : PasswordDialog.Existing(title, message, "Continue", Accept);
        return await ShowDialogAsync(dialog) == ContentDialogResult.Primary ? result : null;
    }

    // WinUI allows one open dialog, so later ones wait their turn. Locking closes the open one and drops those waiting.
    public async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        var session = _lockCount;
        await _dialogGate.WaitAsync();
        try
        {
            // A dialog shown in a hidden window would wait there for whoever opens it next.
            if (session != _lockCount || _exiting || !NativeWindow.IsVisible(Window)) return ContentDialogResult.None;
            _dialog = dialog;
            dialog.XamlRoot = Window.ContentRoot.XamlRoot;
            dialog.RequestedTheme = Window.ContentRoot.ActualTheme;
            // ContentDialog cuts tall content off instead of scrolling it. The margins put the scroll bar beside the content.
            var content = dialog.Content;
            dialog.Content = null;
            dialog.Content = new ScrollViewer { Content = content, Margin = new Thickness(-4, -4, -16, -4), Padding = new Thickness(4, 4, 16, 4) };
            var result = await dialog.ShowAsync();
            return session == _lockCount ? result : ContentDialogResult.None;
        }
        finally
        {
            _dialog = null;
            _dialogGate.Release();
        }
    }
}

// Delays guesses from the fifth wrong password on: 1, 2, 4 … 60 s. Lives as long as the process, across lock and unlock.
public sealed class UnlockBackoff
{
    private const int FreeFailures = 4;
    private const int MaxSeconds = 60;
    private int _failures;
    // Monotonic, so changing the system clock doesn't skip the wait.
    private long _until;

    public int RemainingSeconds => (int)Math.Max(0, (_until - Environment.TickCount64 + 999) / 1000);

    public void AddFailure()
    {
        _failures++;
        if (_failures > FreeFailures)
            _until = Environment.TickCount64 + 1000 * Math.Min(MaxSeconds, 1 << Math.Min(6, _failures - FreeFailures - 1));
    }

    public void Reset() => (_failures, _until) = (0, 0);
}
