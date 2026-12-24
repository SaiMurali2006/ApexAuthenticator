using Apex.App;
using Apex.Design;
using Apex.Platform;
using Apex.UI;
using Apex.Vault;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Apex.Shell;

public sealed partial class SettingsView : UserControl
{
    private const string BackupExtension = ".vault-backup";

    private readonly AppShell _shell;
    private readonly List<Button> _cardButtons = [];
    // True while code, not the user, sets the controls.
    private bool _syncing;

    public SettingsView(AppShell shell)
    {
        InitializeComponent();
        _shell = shell;
        _syncing = true;
        ((RadioButton)ThemeChoices.Children[(int)shell.Settings.Theme]).IsChecked = true;
        AddSwatches();
        ShowAccent();
        foreach (var minutes in AppSettings.AutoLockOptions) AutoLockBox.Items.Add(minutes == 1 ? "1 minute" : $"{minutes} minutes");
        AutoLockBox.SelectedIndex = Array.IndexOf(AppSettings.AutoLockOptions, shell.Settings.AutoLockMinutes);
        VersionText.Text = $"{shell.App.Name} {shell.GetType().Assembly.GetName().Version?.ToString(3)}";
        PrivacyText.Text = $"Your {shell.App.Contents} never leave this PC.";
        ExitButton.Content = $"Exit {shell.App.Name}";
        foreach (var card in shell.SettingsCards) AddCard(card);
        ShowCount();
        HelloSwitch.IsOn = shell.Vault.HasQuickUnlock;
        ShowPhraseState();
        ShowOldCopies();
        _syncing = false;

        Loaded += (_, _) =>
        {
            BackButton.Focus(FocusState.Programmatic);
            _shell.Run(CheckHelloAsync);
        };
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => _shell.ShowHome();

    private void OnExit(object sender, RoutedEventArgs e) => _shell.Exit();

    // Appearance

    private void OnThemeChecked(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        _shell.Settings.Theme = (ThemeChoice)ThemeChoices.Children.IndexOf((UIElement)sender);
        _shell.Theme.SetTheme(_shell.Settings.Theme);
        _shell.Settings.Save();
    }

    private void AddSwatches()
    {
        foreach (var (name, hex) in AccentPalette.Presets)
        {
            if (!Rgba.TryParseHex(hex, out var color)) continue;
            var swatch = new RadioButton
            {
                Style = (Style)Resources["Swatch"], GroupName = "Accent", Tag = hex, Background = new SolidColorBrush(color.ToColor())
            };
            AutomationProperties.SetName(swatch, name);
            ToolTipService.SetToolTip(swatch, name);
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
        else if (!string.Equals(hex, _shell.Settings.Accent, StringComparison.OrdinalIgnoreCase)) SetAccent(hex);
        else HexError.SetMessage(null);
    }

    private void SetAccent(string hex)
    {
        if (!Rgba.TryParseHex(hex, out var color))
        {
            HexError.SetMessage("Use a # and six digits or letters A to F, like #7C73FF.");
            return;
        }
        _shell.Settings.Accent = color.ToHex();
        _shell.Theme.SetAccent(color);
        _shell.Settings.Save();
        ShowAccent();
    }

    private void ShowAccent()
    {
        var wasSyncing = _syncing;
        _syncing = true;
        HexError.SetMessage(null);
        HexBox.Text = _shell.Settings.Accent;
        foreach (var swatch in Swatches.Children.Cast<RadioButton>())
            swatch.IsChecked = string.Equals((string)swatch.Tag, _shell.Settings.Accent, StringComparison.OrdinalIgnoreCase);
        _syncing = wasSyncing;
    }

    // Security

    private async Task CheckHelloAsync()
    {
        var available = await _shell.Device.IsAvailableAsync();
        HelloSwitch.IsEnabled = available || HelloSwitch.IsOn;
        if (!available) HelloText.Text = "Set up Windows Hello in Windows Settings to use this.";
    }

    private void OnHelloToggled(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        _shell.Run(async () =>
        {
            HelloSwitch.IsEnabled = false;
            try
            {
                await (HelloSwitch.IsOn ? _shell.TurnOnQuickUnlockAsync() : _shell.TurnOffQuickUnlockAsync());
            }
            finally
            {
                ShowHelloState();
                HelloSwitch.IsEnabled = true;
            }
        });
    }

    private void ShowHelloState()
    {
        if (_shell.Vault.State != VaultState.Unlocked) return;
        _syncing = true;
        HelloSwitch.IsOn = _shell.Vault.HasQuickUnlock;
        _syncing = false;
    }

    private void OnAutoLockChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || AutoLockBox.SelectedIndex < 0) return;
        _shell.Settings.AutoLockMinutes = AppSettings.AutoLockOptions[AutoLockBox.SelectedIndex];
        _shell.Settings.Save();
        _shell.AutoLock.Start();
    }

    private void OnChangePassword(object sender, RoutedEventArgs e) => _shell.Run(async () =>
    {
        var changed = false;
        await _shell.ShowDialogAsync(PasswordDialog.Change("Change master password",
            _shell.Vault.HasRecoveryPhrase ? "Your recovery phrase stays the same." : "If you forget it, only a recovery phrase can open your vault.", "Change",
            async (current, next) =>
            {
                if (await _shell.ChangePasswordAsync(current, next) is { } error) return error;
                changed = true;
                ShowHelloState();
                return null;
            }));
        if (changed && _shell.Vault.State == VaultState.Unlocked && _shell.Vault.FindOldCopies().Count > 0) await DeleteOldCopiesAsync();
    });

    private void OnMakePhrase(object sender, RoutedEventArgs e) => _shell.Run(async () =>
    {
        if (!await _shell.ConfirmIdentityAsync("Recovery phrase", "Enter your master password first.")) return;
        await PhraseFlow.MakeAsync(_shell);
        ShowPhraseState();
    });

    private void OnRemovePhrase(object sender, RoutedEventArgs e) => _shell.Run(async () =>
    {
        if (!await _shell.ConfirmAsync("Remove your recovery phrase?",
            "Your 12 words will stop opening this vault. Keep them for the backups you already have.", "Remove", true)) return;
        if (await _shell.TrySaveAsync(vault => vault.RemoveRecoveryPhrase())) _shell.Toast("Recovery phrase removed.", ToastKind.Success);
        ShowPhraseState();
    });

    private void ShowPhraseState()
    {
        if (_shell.Vault.State != VaultState.Unlocked) return;
        var on = _shell.Vault.HasRecoveryPhrase;
        PhraseText.Text = on
            ? "On. Your 12 words open this vault if you forget your master password."
            : "12 words that open this vault if you forget your master password.";
        PhraseButton.Content = on ? "Make a new phrase" : "Make a recovery phrase";
        RemovePhraseButton.Visibility = ViewHelpers.Visible(on);
        BackupText.Text = on
            ? "A backup is an encrypted file. It opens with the master password or recovery phrase you use today, even if you change them later."
            : "A backup is an encrypted file. It opens with the master password you use today, even if you change it later.";
    }

    private void OnDeleteOldCopies(object sender, RoutedEventArgs e) => _shell.Run(DeleteOldCopiesAsync);

    private async Task DeleteOldCopiesAsync()
    {
        var confirmed = await _shell.ConfirmAsync("Delete old vault copies?",
            $"{_shell.App.Name} kept a copy of your vault from before its upgrade. It still opens with the password you used then. Deleting it can't be undone.",
            "Delete", true);
        if (!confirmed) return;
        await _shell.RunVaultAsync(vault => vault.DeleteOldCopies());
        ShowOldCopies();
        _shell.Toast("Old copies deleted.", ToastKind.Success);
    }

    private void ShowOldCopies() => OldCopies.Visibility = ViewHelpers.Visible(_shell.Vault.FindOldCopies().Count > 0);

    // Backup and the app's own cards

    private void ShowCount()
    {
        ExportButton.IsEnabled = _shell.Vault.Count > 0;
        foreach (var button in _cardButtons) button.IsEnabled = ExportButton.IsEnabled;
    }

    private void AddCard(SettingsCard card)
    {
        var button = new Button { Content = card.Button, Style = Shared("ApexButton"), HorizontalAlignment = HorizontalAlignment.Stretch };
        button.Click += (_, _) => _shell.Run(card.Run);
        if (card.NeedsItems) _cardButtons.Add(button);
        AppCards.Children.Add(new TextBlock { Text = card.Title, Style = (Style)Resources["SectionTitle"] });
        AppCards.Children.Add(new Border
        {
            Style = Shared("ApexCard"),
            Child = new StackPanel { Spacing = 12, Children = { new TextBlock { Text = card.Description, Style = (Style)Resources["Description"] }, button } }
        });

        static Style Shared(string key) => (Style)Application.Current.Resources[key];
    }

    private void OnExport(object sender, RoutedEventArgs e) => _shell.Run(async () =>
    {
        var path = await FileDialogs.SaveAsync(_shell.Hwnd, $"{_shell.App.Name} {DateTime.Now:yyyy-MM-dd}", $"{_shell.App.Name} backup", BackupExtension);
        if (path is null || _shell.Vault.State != VaultState.Unlocked) return;
        await _shell.ShowDialogAsync(PasswordDialog.Existing("Export backup", "Enter your master password. The backup will open with the same one.", "Export",
            password => _shell.ExportBackupAsync(path, password)));
    });

    private void OnImport(object sender, RoutedEventArgs e) => _shell.Run(async () =>
    {
        var path = await FileDialogs.OpenAsync(_shell.Hwnd, BackupExtension, ".vault");
        if (path is null || _shell.Vault.State != VaultState.Unlocked) return;
        var dialog = PasswordDialog.Existing("Import backup", "Enter the password this backup was made with.", "Import",
            password => ImportAsync(_shell.ImportBackupAsync(path, password)), _shell.Vault.BackupHasRecoveryPhrase(path));
        await _shell.ShowDialogAsync(dialog);
        if (!dialog.PhraseChosen) return;
        await _shell.ShowDialogAsync(new PhraseDialog("Import backup", "Type the 12 words you had when this backup was made, in order.", "Import",
            phrase => ImportAsync(_shell.ImportBackupAsync(path, phrase))));
    });

    private async Task<string?> ImportAsync(Task<string?> import)
    {
        var error = await import;
        if (error is null) ShowCount();
        return error;
    }
}
