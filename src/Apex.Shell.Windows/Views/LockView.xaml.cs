using Apex.Design;
using Apex.UI;
using Apex.Vault;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace Apex.Shell;

public sealed partial class LockView : UserControl
{
    private readonly AppShell _shell;
    private readonly bool _creating;
    private readonly bool _helloEnabled;
    private readonly DispatcherQueueTimer _countdown;
    private bool _busy;

    public LockView(AppShell shell)
    {
        InitializeComponent();
        _shell = shell;
        Mark.Mark = shell.Mark;
        _creating = shell.Vault.State == VaultState.Missing;
        _helloEnabled = !_creating && shell.Vault.HasQuickUnlock;

        TitleText.Text = _creating ? "Create a master password" : $"Unlock {shell.App.Name}";
        IntroText.Text = _creating
            ? $"It locks your {shell.App.Contents} on this PC. Keep a copy somewhere safe in case you forget it."
            : $"Enter your master password to see your {shell.App.Contents}.";
        PasswordInput.Visibility = ViewHelpers.Visible(!_creating);
        NewFields.Visibility = ViewHelpers.Visible(_creating);
        HelloButton.Visibility = ViewHelpers.Visible(_helloEnabled);
        ForgotLink.Visibility = ViewHelpers.Visible(!_creating && shell.Vault.HasRecoveryPhrase);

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
        if (_helloEnabled && !_busy) _shell.Run(() => UnlockWithHelloAsync(false));
    }

    private void OnSubmitClick(object sender, RoutedEventArgs e) => Submit();

    private void OnHelloClick(object sender, RoutedEventArgs e) => _shell.Run(() => UnlockWithHelloAsync(true));

    private void OnForgotClick(object sender, RoutedEventArgs e) => _shell.Run(() => PhraseFlow.RecoverAsync(_shell));

    private void OnPasswordKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        Submit();
    }

    private void Submit()
    {
        if (!_busy && SubmitButton.IsEnabled) _shell.Run(SubmitAsync);
    }

    private async Task SubmitAsync()
    {
        if (_creating && NewFields.Validate() is { } problem) { ShowError(problem); return; }
        var password = _creating ? NewFields.Password : PasswordInput.Password;
        if (password.Length == 0) { ShowError("Enter your master password."); return; }

        if (!_creating) ClearInputs();
        SetBusy(true);
        var outcome = _creating ? new(await _shell.CreateVaultAsync(password), false, false) : await _shell.UnlockAsync(password);
        SetBusy(false);
        StartAgainButton.Visibility = ViewHelpers.Visible(outcome.Damaged);
        if (outcome.Error is { } error) { ShowError(error); return; }

        _shell.ShowHome();
        if (outcome.Upgraded) _shell.Toast($"Vault upgraded. Once your {_shell.App.Contents} look right, delete the old copy in Settings.", ToastKind.Success);
        if (_creating) await PhraseFlow.OfferAsync(_shell);
    }

    private void OnStartAgainClick(object sender, RoutedEventArgs e) => _shell.Run(async () =>
    {
        if (!await _shell.ConfirmAsync("Start with an empty vault?",
            $"{_shell.App.Name} keeps the damaged file and won't delete it. If you have a backup, you can import it in Settings afterwards.", "Start again", false)) return;
        await _shell.RunVaultAsync(vault => vault.SetAside());
        _shell.ShowLock();
    });

    private void OnCountdown(DispatcherQueueTimer sender, object args) => UpdateButton();

    private async Task UnlockWithHelloAsync(bool requested)
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            var (unlocked, error) = await _shell.UnlockWithDeviceAsync(requested);
            SetBusy(false);
            if (unlocked) _shell.ShowHome();
            else if (error is not null) ShowError(error);
            else FocusInput();
        }
        finally
        {
            SetBusy(false);
        }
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
        var wait = _shell.Runner.Backoff.RemainingSeconds;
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
