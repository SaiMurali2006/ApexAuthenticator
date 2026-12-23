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
            ? "It locks your codes on this PC. A forgotten password can't be recovered, so keep a copy somewhere safe."
            : "Enter your master password to see your codes.";
        PasswordInput.Visibility = ViewHelpers.Visible(!_creating);
        NewFields.Visibility = ViewHelpers.Visible(_creating);
        HelloButton.Visibility = ViewHelpers.Visible(_helloEnabled);

        _countdown = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        _countdown.Interval = TimeSpan.FromMilliseconds(250);
        _countdown.Tick += (_, _) => UpdateButton();
        Loaded += (_, _) => { UpdateButton(); FocusInput(); };
        Unloaded += (_, _) => { _countdown.Stop(); ClearInputs(); };
    }

    // The user opened the window, as opposed to the vault locking under an open one.
    public void OnWindowOpened()
    {
        FocusInput();
        if (_helloEnabled && !_busy) _host.Run(() => UnlockWithHelloAsync(false));
    }

    private void OnSubmitClick(object sender, RoutedEventArgs e) => Submit();

    private void OnHelloClick(object sender, RoutedEventArgs e) => _host.Run(() => UnlockWithHelloAsync(true));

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
        var oldVault = OldVaultCopy;
        var hadOldVault = File.Exists(oldVault);
        var error = await _host.AttemptAsync(vault =>
        {
            if (_creating) vault.Create(password);
            else vault.Unlock(password);
        });
        SetBusy(false);
        if (error is not null) { ShowError(error); return; }

        _host.ShowVault();
        if (!hadOldVault && File.Exists(oldVault))
            _host.Toast("Your vault was upgraded to stronger encryption.", ToastKind.Success);
    }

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
                await _host.RunVaultAsync(vault => { vault.UnlockWithSignature(signature); return true; });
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

    // The vault service copies a version 1 vault here when it upgrades it.
    private string OldVaultCopy => Path.Combine(Path.GetDirectoryName(_host.Vault.VaultPath)!, "data.v1.vault");

    private void SetBusy(bool busy)
    {
        _busy = busy;
        PasswordInput.IsEnabled = NewFields.IsEnabled = HelloButton.IsEnabled = !busy;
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
