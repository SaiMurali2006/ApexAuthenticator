using System.Security.Cryptography;
using ApexAuth.Core.Vault;
using ApexAuth.Platform;
using ApexAuth.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace ApexAuth.Views;

public sealed partial class SettingsView : UserControl
{
    private const string BackupExtension = ".vault-backup";
    // Same order as ThemeService.Presets.
    private static readonly string[] SwatchNames = ["Violet", "Blue", "Teal", "Green", "Orange", "Coral", "Purple", "Grey"];

    private readonly AppHost _host;
    // True while code, not the user, sets the controls.
    private bool _syncing;

    public SettingsView(AppHost host)
    {
        InitializeComponent();
        _host = host;
        _syncing = true;
        ((RadioButton)ThemeChoices.Children[(int)host.Settings.Theme]).IsChecked = true;
        AddSwatches();
        ShowAccent();
        foreach (var minutes in SettingsService.AutoLockOptions) AutoLockBox.Items.Add(minutes == 1 ? "1 minute" : $"{minutes} minutes");
        AutoLockBox.SelectedIndex = Array.IndexOf(SettingsService.AutoLockOptions, host.Settings.AutoLockMinutes);
        VersionText.Text = $"ApexAuth {typeof(App).Assembly.GetName().Version?.ToString(3)}";
        TransferButton.IsEnabled = ExportButton.IsEnabled = host.Vault.Accounts.Count > 0;
        HelloSwitch.IsOn = host.Vault.HasQuickUnlock;
        ShowPhraseState();
        ShowOldCopies();
        _syncing = false;

        Loaded += (_, _) =>
        {
            BackButton.Focus(FocusState.Programmatic);
            _host.Run(CheckHelloAsync);
        };
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => _host.ShowVault();

    private void OnExit(object sender, RoutedEventArgs e) => _host.Exit();

    // Appearance

    private void OnThemeChecked(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        _host.Theme.SetTheme((ThemeChoice)ThemeChoices.Children.IndexOf((UIElement)sender));
    }

    private void AddSwatches()
    {
        for (var i = 0; i < ThemeService.Presets.Length; i++)
        {
            var hex = ThemeService.Presets[i];
            if (!ThemeService.TryParseHex(hex, out var color)) continue;
            var swatch = new RadioButton
            {
                Style = (Style)Resources["Swatch"], GroupName = "Accent", Tag = hex, Background = new SolidColorBrush(color)
            };
            AutomationProperties.SetName(swatch, SwatchNames[i]);
            ToolTipService.SetToolTip(swatch, SwatchNames[i]);
            swatch.Checked += (_, _) => { if (!_syncing) SetAccent(hex); };
            Swatches.Children.Add(swatch);
        }
    }

    private void OnHexLostFocus(object sender, RoutedEventArgs e) => CommitHex();

    private void OnHexKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        CommitHex();
    }

    private void CommitHex()
    {
        var hex = HexBox.Text.Trim();
        if (hex.Length == 0) ShowAccent();
        else if (!string.Equals(hex, _host.Settings.Accent, StringComparison.OrdinalIgnoreCase)) SetAccent(hex);
        else HexError.SetMessage(null);
    }

    private void SetAccent(string hex)
    {
        if (!_host.Theme.TrySetAccent(hex))
        {
            HexError.SetMessage("Use a # and six digits or letters A to F, like #7C73FF.");
            return;
        }
        ShowAccent();
    }

    private void ShowAccent()
    {
        var wasSyncing = _syncing;
        _syncing = true;
        HexError.SetMessage(null);
        HexBox.Text = _host.Settings.Accent;
        foreach (var swatch in Swatches.Children.Cast<RadioButton>())
            swatch.IsChecked = string.Equals((string)swatch.Tag, _host.Settings.Accent, StringComparison.OrdinalIgnoreCase);
        _syncing = wasSyncing;
    }

    // Security

    private async Task CheckHelloAsync()
    {
        var available = await WindowsHello.IsAvailableAsync();
        HelloSwitch.IsEnabled = available || HelloSwitch.IsOn;
        if (!available) HelloText.Text = "Set up Windows Hello in Windows Settings to use this.";
    }

    private void OnHelloToggled(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        _host.Run(async () =>
        {
            HelloSwitch.IsEnabled = false;
            try
            {
                if (HelloSwitch.IsOn) await EnableHelloAsync();
                else if (await _host.TrySaveAsync(vault => vault.DisableQuickUnlock())) await WindowsHello.RemoveAsync();
            }
            finally
            {
                ShowHelloState();
                HelloSwitch.IsEnabled = true;
            }
        });
    }

    private async Task EnableHelloAsync()
    {
        if (!await _host.ConfirmMasterPasswordAsync("Turn on Windows Hello", "Enter your master password first. You can always unlock with it, too.", "Continue")) return;
        var challenge = VaultService.NewQuickUnlockChallenge();
        var signature = await WindowsHello.EnrollAsync(challenge, _host.Hwnd);
        if (signature is null)
        {
            _host.Toast("Windows Hello wasn't turned on. Try again when you're ready.");
            return;
        }
        try
        {
            if (await _host.TrySaveAsync(vault => vault.EnableQuickUnlock(challenge, signature)))
                _host.Toast("Windows Hello is on.", ToastKind.Success);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(signature);
        }
    }

    private void ShowHelloState()
    {
        if (_host.Vault.State != VaultState.Unlocked) return;
        _syncing = true;
        HelloSwitch.IsOn = _host.Vault.HasQuickUnlock;
        _syncing = false;
    }

    private void OnAutoLockChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || AutoLockBox.SelectedIndex < 0) return;
        _host.Settings.AutoLockMinutes = SettingsService.AutoLockOptions[AutoLockBox.SelectedIndex];
        _host.Settings.Save();
        _host.AutoLock.Start();
    }

    private void OnChangePassword(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        var hadHello = _host.Vault.HasQuickUnlock;
        var changed = false;
        await _host.ShowDialogAsync(PasswordDialog.Change("Change master password",
            _host.Vault.HasRecoveryPhrase ? "Your recovery phrase stays the same." : "If you forget it, only a recovery phrase can open your vault.", "Change",
            (current, next) => AttemptAsync(vault => vault.ChangePassword(current, next), () =>
            {
                changed = true;
                ShowHelloState();
                _host.Toast(hadHello ? "Password changed. Turn Windows Hello on again to keep using it." : "Password changed.", ToastKind.Success);
                if (hadHello) _ = WindowsHello.RemoveAsync();
            })));
        if (changed && _host.Vault.State == VaultState.Unlocked && _host.Vault.FindOldCopies().Count > 0) await DeleteOldCopiesAsync();
    });

    private void OnMakePhrase(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        if (!await _host.ConfirmIdentityAsync("Recovery phrase", "Enter your master password first.")) return;
        await PhraseFlow.MakeAsync(_host);
        ShowPhraseState();
    });

    private void OnRemovePhrase(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        if (!await _host.ConfirmAsync("Remove your recovery phrase?",
            "Your 12 words will stop opening this vault. Keep them for the backups you already have.", "Remove", true)) return;
        if (await _host.TrySaveAsync(vault => vault.RemoveRecoveryPhrase())) _host.Toast("Recovery phrase removed.", ToastKind.Success);
        ShowPhraseState();
    });

    private void ShowPhraseState()
    {
        if (_host.Vault.State != VaultState.Unlocked) return;
        var on = _host.Vault.HasRecoveryPhrase;
        PhraseText.Text = on
            ? "On. Your 12 words open this vault if you forget your master password."
            : "12 words that open this vault if you forget your master password.";
        PhraseButton.Content = on ? "Make a new phrase" : "Make a recovery phrase";
        RemovePhraseButton.Visibility = ViewHelpers.Visible(on);
        BackupText.Text = on
            ? "A backup is an encrypted file. It opens with the master password or recovery phrase you use today, even if you change them later."
            : "A backup is an encrypted file. It opens with the master password you use today, even if you change it later.";
    }

    // `done` runs whenever the work went through, even when the window was closed or the app locked before it finished.
    private async Task<string?> AttemptAsync(Action<VaultService> work, Action done, UnlockBackoff? backoff = null)
    {
        var finished = false;
        var error = await _host.AttemptAsync(vault => { work(vault); finished = true; }, backoff);
        if (!finished) return error;
        done();
        return null;
    }

    private void OnDeleteOldCopies(object sender, RoutedEventArgs e) => _host.Run(DeleteOldCopiesAsync);

    private async Task DeleteOldCopiesAsync()
    {
        var confirmed = await _host.ConfirmAsync("Delete old vault copies?",
            "ApexAuth kept a copy of your vault from before its upgrade. It still opens with the password you used then. Deleting it can't be undone.",
            "Delete", true);
        if (!confirmed) return;
        await _host.RunVaultAsync(vault => vault.DeleteOldCopies());
        ShowOldCopies();
        _host.Toast("Old copies deleted.", ToastKind.Success);
    }

    private void ShowOldCopies() => OldCopies.Visibility = ViewHelpers.Visible(_host.Vault.FindOldCopies().Count > 0);

    // Backup and transfer

    private void OnExport(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        var path = await FileDialogs.SaveAsync(_host.Hwnd, $"ApexAuth {DateTime.Now:yyyy-MM-dd}", "ApexAuth backup", BackupExtension);
        if (path is null || _host.Vault.State != VaultState.Unlocked) return;
        await _host.ShowDialogAsync(PasswordDialog.Existing("Export backup", "Enter your master password. The backup will open with the same one.", "Export",
            password => AttemptAsync(vault =>
            {
                if (!vault.VerifyPassword(password)) throw new WrongPasswordException();
                vault.ExportBackup(path, password);
            }, () => _host.Toast("Backup saved.", ToastKind.Success))));
    });

    private void OnImport(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        var path = await FileDialogs.OpenAsync(_host.Hwnd, BackupExtension, ".vault");
        if (path is null || _host.Vault.State != VaultState.Unlocked) return;
        var dialog = PasswordDialog.Existing("Import backup", "Enter the password this backup was made with.", "Import",
            password => ImportAsync(vault => vault.ImportBackup(path, password)), VaultService.BackupHasRecoveryPhrase(path));
        await _host.ShowDialogAsync(dialog);
        if (!dialog.PhraseChosen) return;
        await _host.ShowDialogAsync(new PhraseDialog("Import backup", "Type the 12 words you had when this backup was made, in order.", "Import",
            phrase => ImportAsync(vault => vault.ImportBackup(path, phrase))));
    });

    private Task<string?> ImportAsync(Func<VaultService, ImportResult> import)
    {
        var result = default(ImportResult);
        return AttemptAsync(vault => result = import(vault), () =>
        {
            TransferButton.IsEnabled = ExportButton.IsEnabled = _host.Vault.Accounts.Count > 0;
            _host.Toast(AddFlow.Describe(result), result.Added > 0 ? ToastKind.Success : ToastKind.Info);
        }, _host.ImportBackoff);
    }

    private void OnTransfer(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        if (!await _host.ConfirmIdentityAsync("Move to phone", "The QR codes hold the secrets for your accounts. Enter your master password to show them.")) return;
        await _host.ShowDialogAsync(new TransferDialog(_host.Vault.Accounts));
    });
}
