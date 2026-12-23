using System.Security.Cryptography;
using ApexAuth.Core.Vault;
using ApexAuth.Motion;
using ApexAuth.Platform;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace ApexAuth.Views;

public sealed partial class LockView : UserControl
{
    private readonly AppHost _host;
    private readonly bool _creating;
    private readonly bool _helloEnabled;
    private readonly DispatcherQueueTimer _countdown;
    private bool _busy;

    public LockView(AppHost host)
    {
        InitializeComponent();
        _host = host;
        _creating = host.Vault.State == VaultState.Missing;
        _helloEnabled = !_creating && host.Vault.HasQuickUnlock;

        TitleText.Text = _creating ? "Create a master password" : "Unlock ApexAuth";
        IntroText.Text = _creating
            ? "It locks your codes on this PC. Keep a copy somewhere safe in case you forget it."
            : "Enter your master password to see your codes.";
        PasswordInput.Visibility = ViewHelpers.Visible(!_creating);
        NewFields.Visibility = ViewHelpers.Visible(_creating);
        HelloButton.Visibility = ViewHelpers.Visible(_helloEnabled);
        ForgotLink.Visibility = ViewHelpers.Visible(!_creating && host.Vault.HasRecoveryPhrase);

        _countdown = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        _countdown.Interval = TimeSpan.FromMilliseconds(250);
        Loaded += (_, _) =>
        {
            _countdown.Tick += OnCountdown;
            UpdateButton();
            FocusInput();
        };
        Unloaded += (_, _) =>
        {
            // The native timer holds its handler strongly, which would keep this view alive.
            _countdown.Stop();
            _countdown.Tick -= OnCountdown;
            ClearInputs();
        };
    }

    // The user opened the window, as opposed to the vault locking under an open one.
    public void OnWindowOpened()
    {
        FocusInput();
        if (_helloEnabled && !_busy) _host.Run(() => UnlockWithHelloAsync(false));
    }

    private void OnSubmitClick(object sender, RoutedEventArgs e) => Submit();

    private void OnHelloClick(object sender, RoutedEventArgs e) => _host.Run(() => UnlockWithHelloAsync(true));

    private void OnForgotClick(object sender, RoutedEventArgs e) => _host.Run(() => PhraseFlow.RecoverAsync(_host));

    private void OnPasswordKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        Submit();
    }

    private void Submit()
    {
        if (!_busy && SubmitButton.IsEnabled) _host.Run(SubmitAsync);
    }

    private async Task SubmitAsync()
    {
        if (_creating && NewFields.Validate() is { } problem) { ShowError(problem); return; }
        var password = _creating ? NewFields.Password : PasswordInput.Password;
        if (password.Length == 0) { ShowError("Enter your master password."); return; }

        if (!_creating) ClearInputs();
        SetBusy(true);
        var upgraded = false;
        var damaged = false;
        var error = await _host.AttemptAsync(vault =>
        {
            if (_creating) { vault.Create(password); return; }
            var copies = vault.FindOldCopies().Count;
            try { vault.Unlock(password); }
            catch (VaultCorruptException ex)
            {
                damaged = !ex.NeedsUpdate;
                throw;
            }
            upgraded = vault.FindOldCopies().Count > copies;
        });
        SetBusy(false);
        StartAgainButton.Visibility = ViewHelpers.Visible(damaged);
        if (error is not null) { ShowError(error); return; }

        _host.ShowVault();
        if (upgraded) _host.Toast("Vault upgraded. Once your codes look right, delete the old copy in Settings.", ToastKind.Success);
        if (_creating) await PhraseFlow.OfferAsync(_host);
    }

    private void OnStartAgainClick(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        if (!await _host.ConfirmAsync("Start with an empty vault?",
            "ApexAuth keeps the damaged file and won't delete it. If you have a backup, you can import it in Settings afterwards.", "Start again", false)) return;
        await _host.RunVaultAsync(vault => vault.SetAside());
        _host.ShowLock();
    });

    private void OnCountdown(DispatcherQueueTimer sender, object args) => UpdateButton();

    private async Task UnlockWithHelloAsync(bool requested)
    {
        if (_busy) return;
        SetBusy(true);
        string? error = null;
        byte[]? signature = null;
        try
        {
            signature = await WindowsHello.SignAsync(_host.Vault.QuickUnlockChallenge, _host.Hwnd);
            // The app locked again while the prompt was open.
            if (_host.Window.View != this) return;
            if (signature is null)
            {
                if (requested) error = "Windows Hello didn't work. Use your master password.";
            }
            else
            {
                await _host.RunVaultAsync(vault => vault.UnlockWithSignature(signature));
                _host.Backoff.Reset();
                _host.ShowVault();
            }
        }
        catch (Exception ex) when (ex is not VaultLockedException)
        {
            error = "Windows Hello couldn't unlock the vault. Use your master password.";
        }
        finally
        {
            if (signature is not null) CryptographicOperations.ZeroMemory(signature);
            SetBusy(false);
        }
        if (error is not null) ShowError(error);
        else FocusInput();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        PasswordInput.IsEnabled = NewFields.IsEnabled = HelloButton.IsEnabled = ForgotLink.IsEnabled = !busy;
        Busy.IsActive = busy;
        Busy.Visibility = ViewHelpers.Visible(busy);
        if (busy) Error.SetMessage(null);
        UpdateButton();
    }

    private void UpdateButton()
    {
        var wait = _host.Backoff.RemainingSeconds;
        SubmitButton.IsEnabled = !_busy && wait == 0;
        SubmitText.Text = (_busy, wait, _creating) switch
        {
            (true, _, true) => "Creating…",
            (true, _, false) => "Unlocking…",
            (_, > 0, _) => $"Try again in {wait} s",
            (_, _, true) => "Create vault",
            _ => "Unlock"
        };
        AutomationProperties.SetName(SubmitButton, SubmitText.Text);
        if (wait > 0 && IsLoaded) _countdown.Start();
        else _countdown.Stop();
    }

    private void ShowError(string message)
    {
        Error.SetMessage(message);
        Springs.Shake(_creating ? NewFields : PasswordInput);
        FocusInput();
    }

    private void FocusInput()
    {
        if (_creating) NewFields.FocusFirst();
        else PasswordInput.Focus(FocusState.Programmatic);
    }

    private void ClearInputs()
    {
        PasswordInput.Password = "";
        NewFields.Clear();
    }
}
