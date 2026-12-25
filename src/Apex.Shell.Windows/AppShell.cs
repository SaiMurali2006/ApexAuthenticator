using System.Diagnostics;
using Apex.App;
using Apex.Design;
using Apex.Platform;
using Apex.UI;
using Apex.Vault;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Apex.Shell;

// An app of the family that knows what its vault holds. Everything an app has to supply is on this class and AppShell.
public abstract class AppShell<T> : AppShell where T : class
{
    protected AppShell(AppIdentity app, AppMark mark, Vault<T> vault) : base(app, mark, vault) => Vault = vault;

    public new Vault<T> Vault { get; }

    public Task<TResult> RunVaultAsync<TResult>(Func<Vault<T>, TResult> work) => Runner.RunAsync(() => work(Vault));
    public Task RunVaultAsync(Action<Vault<T>> work) => RunVaultAsync(vault => { work(vault); return true; });

    // Saves a change. On failure the user is told that it wasn't saved.
    public Task<bool> TrySaveAsync(Action<Vault<T>> change) => base.TrySaveAsync(_ => change(Vault));
}

// The Windows side of an AppSession: window, tray icon, theme, auto-lock and dialogs. Views receive this instance; nothing else is global.
public abstract class AppShell : AppSession
{
    private const int WindowWidth = 400;
    private const int WindowHeight = 640;
    private static readonly TimeSpan DialogErrorTime = TimeSpan.FromSeconds(6);

    private readonly DispatcherQueue _ui = DispatcherQueue.GetForCurrentThread();
    private readonly SemaphoreSlim _dialogGate = new(1, 1);
    private readonly SessionWatcher _session;
    private readonly TrayIcon _tray;
    private IHomeView? _home;
    private ContentDialog? _dialog;
    // At the bottom of the open dialog.
    private TextBlock? _dialogError;

    public AppMark Mark { get; }
    public ThemeService Theme { get; }
    public override IQuickUnlockDevice Device { get; }
    public SecureClipboard Clipboard { get; }
    public AutoLock AutoLock { get; }
    public ShellWindow Window { get; }

    private protected AppShell(AppIdentity app, AppMark mark, IVault vault) : base(app, vault)
    {
        Mark = mark;
        Theme = new ThemeService(Settings.Theme, Rgba.TryParseHex(Settings.Accent, out var accent) ? accent : default);
        Device = new HelloDevice(app.QuickUnlockName, () => Hwnd);
        Clipboard = new SecureClipboard();
        AutoLock = new AutoLock(Settings);
        Window = new ShellWindow(app, mark);
        Theme.Attach(Window, Window.ContentRoot);
        NativeWindow.Configure(Window, WindowWidth, WindowHeight, app.AllowScreenCapture);
        NativeWindow.SetIcon(Window, DrawIcon);
        _tray = new TrayIcon(app.Name, DrawIcon);
        _session = new SessionWatcher(Window);
    }

    public nint Hwnd => NativeWindow.Handle(Window);

    // What the app supplies

    // The view behind the lock screen. Made after an unlock and dropped when the vault locks. It must also be a UIElement.
    protected abstract IHomeView CreateHome();

    // Extra cards for Settings.
    protected internal virtual IReadOnlyList<SettingsCard> SettingsCards => [];

    // Start and end

    // The body of an app's OnLaunched.
    public static void Launch(Application application, AppIdentity app, Func<AppShell> create)
    {
        AppShell? shell = null;
        application.UnhandledException += (_, e) =>
        {
            // Type and stack only: an exception message could carry a secret.
            Debug.WriteLine($"{e.Exception.GetType()}\n{e.Exception.StackTrace}");
            e.Handled = shell?.TryRecover() ?? false;
        };
        // Not earlier: with the DLL search path restricted before this point, WinUI can't find its theme resources and the app dies on startup.
        ProcessHardening.Apply();
        try
        {
            shell = create();
            shell.Start();
        }
        catch (Exception ex)
        {
            // Nothing secret is loaded yet, so the message is safe to show.
            ErrorBox.Show(app.Name, $"{app.Name} couldn't start. Restart your PC and try again.\n\n{ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");
            Environment.Exit(1);
        }
    }

    private void Start()
    {
        Window.HideRequested += HideToTray;
        Window.BackRequested += GoBack;
        Theme.Changed += () =>
        {
            _tray.Redraw();
            NativeWindow.SetIcon(Window, DrawIcon);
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

    public void Exit()
    {
        if (Closing) return;
        LockVault();
        Closing = true;
        NativeWindow.Hide(Window);
        _ = FinishExitAsync();
    }

    private async Task FinishExitAsync()
    {
        // Lets a running save or export finish. Nothing can start after this.
        await Runner.CloseAsync();
        try
        {
            _session.Dispose();
            _tray.Dispose();
            Clipboard.Dispose();
            Window.AllowClose = true;
            Window.Close();
        }
        finally
        {
            Application.Current.Exit();
        }
    }

    // Navigation

    public override void ShowLock()
    {
        _home?.SetActive(false);
        _home = null;
        _tray.CanLock = false;
        AutoLock.Stop();
        Window.Show(new LockView(this));
    }

    public override void ShowHome()
    {
        if (Vault.State != VaultState.Unlocked) { ShowLock(); return; }
        _tray.CanLock = true;
        AutoLock.Start();
        _home ??= CreateHome();
        Window.Show((UIElement)_home);
        SyncActivity();
    }

    public void ShowSettings()
    {
        Window.Show(new SettingsView(this), Motion.PageRiseBy);
        SyncActivity();
    }

    public void HideToTray()
    {
        // An open dialog may show a secret, and whoever opens the window next hasn't confirmed who they are.
        CloseDialog();
        NativeWindow.Hide(Window);
        SyncActivity();
        FreeMemorySoon();
    }

    public void ShowFromTray()
    {
        if (Closing) return;
        var opening = !NativeWindow.IsVisible(Window);
        if (opening) NativeWindow.PlaceNearTray(Window);
        NativeWindow.ShowAndFocus(Window);
        if (!opening) return;
        Window.PlayEntrance();
        SyncActivity();
        (Window.View as LockView)?.OnWindowOpened();
        ShowHeldToast();
    }

    private void GoBack()
    {
        if (Window.View is SettingsView) ShowHome();
        else if (Window.View is not IHomeView view || !view.GoBack()) HideToTray();
    }

    private void SyncActivity() =>
        _home?.SetActive(ReferenceEquals(Window.View, _home) && NativeWindow.IsVisible(Window));

    private byte[] DrawIcon(int size) => Mark.Render(size, Theme.Accent);

    private void OnUi(Action action)
    {
        if (_ui.HasThreadAccess) action();
        else _ui.TryEnqueue(() => action());
    }

    // Dialogs and messages

    protected override bool IsWindowVisible => NativeWindow.IsVisible(Window);
    protected override async void ShowToast(string message, ToastKind kind)
    {
        // Behind a dialog nobody would see it.
        if (kind != ToastKind.Error || _dialogError is not { } line)
        {
            Window.ShowToast(message, kind);
            return;
        }
        line.SetMessage(message);
        await Task.Delay(DialogErrorTime);
        if (line.Text == message) line.SetMessage(null);
    }

    protected override void ClearClipboardIfOurs() => Clipboard.ClearIfOurs();
    protected override void CloseDialog() => _dialog?.Hide();

    protected override async Task<bool> AskPasswordAsync(string title, string message, string confirmText, Func<string, Task<string?>> check) =>
        await ShowDialogAsync(PasswordDialog.Existing(title, message, confirmText, check)) == ContentDialogResult.Primary;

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
        if (destructive)
        {
            dialog.PrimaryButtonStyle = (Style)resources["ApexDangerButton"];
            // The dialog would put the focus on the first button, so pressing Enter twice in a menu would delete something.
            dialog.Opened += (_, _) => (FocusManager.FindLastFocusableElement(dialog) as Control)?.Focus(FocusState.Programmatic);
        }
        return await ShowDialogAsync(dialog) == ContentDialogResult.Primary;
    }

    // WinUI allows one open dialog, so later ones wait their turn. Locking closes the open one and drops those waiting.
    public async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        var lockCount = LockCount;
        await _dialogGate.WaitAsync();
        try
        {
            // A dialog shown in a hidden window would wait there for whoever opens it next.
            if (lockCount != LockCount || Closing || !NativeWindow.IsVisible(Window)) return ContentDialogResult.None;
            _dialog = dialog;
            dialog.XamlRoot = Window.ContentRoot.XamlRoot;
            dialog.RequestedTheme = Window.ContentRoot.ActualTheme;
            // ContentDialog cuts tall content off instead of scrolling it. The margins put the scroll bar beside the content.
            var content = dialog.Content;
            dialog.Content = null;
            var body = new Grid { RowDefinitions = { new RowDefinition(), new RowDefinition { Height = GridLength.Auto } } };
            body.Children.Add(new ScrollViewer { Content = content, Margin = new Thickness(-4, -4, -16, -4), Padding = new Thickness(4, 4, 16, 4) });
            _dialogError = new TextBlock { Style = (Style)Application.Current.Resources["ApexErrorText"], Margin = new Thickness(0, 12, 0, 0) };
            Grid.SetRow(_dialogError, 1);
            body.Children.Add(_dialogError);
            dialog.Content = body;
            var result = await dialog.ShowAsync();
            return lockCount == LockCount ? result : ContentDialogResult.None;
        }
        finally
        {
            _dialog = null;
            _dialogError = null;
            _dialogGate.Release();
        }
    }
}
