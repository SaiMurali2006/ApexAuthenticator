using System.Globalization;
using System.Security.Cryptography;
using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;
using ApexAuth.Core.Vault;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth.Views;

// Adds an account from its setup key, or renames an existing one. Saves before it closes, so a failure loses no input.
public sealed partial class AccountDialog : ContentDialog
{
    private readonly AppHost _host;
    private readonly Account? _existing;

    public AccountDialog(AppHost host, Account? existing = null)
    {
        InitializeComponent();
        (_host, _existing) = (host, existing);
        Title = existing is null ? "Enter setup key" : "Edit account";
        PrimaryButtonText = existing is null ? "Add" : "Save";
        if (existing is null) return;
        ServiceBox.Text = existing.Issuer;
        NameBox.Text = existing.Name;
        KeyFields.Visibility = Visibility.Collapsed;
    }

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args) => KeyBox.Text = "";

    private void OnTypeChanged(object sender, SelectionChangedEventArgs e)
    {
        // Raised while the XAML is still loading, before the boxes exist.
        if (PeriodBox is null || CounterBox is null) return;
        PeriodBox.Visibility = ViewHelpers.Visible(TypeBox.SelectedIndex == 0);
        CounterBox.Visibility = ViewHelpers.Visible(TypeBox.SelectedIndex == 1);
    }

    private void OnKeyLostFocus(object sender, RoutedEventArgs e)
    {
        var valid = Base32.TryDecode(KeyBox.Text, out var secret);
        CryptographicOperations.ZeroMemory(secret);
        KeyError.SetMessage(valid || KeyBox.Text.Length == 0 ? null : BadKey);
    }

    private static string BadKey => "Check the key. It only uses the letters A to Z and the digits 2 to 7.";

    private async void OnSubmit(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        Account? account = null;
        try
        {
            account = Read();
            if (account is null) { args.Cancel = true; return; }
            IsPrimaryButtonEnabled = false;
            var error = await SaveAsync(account);
            args.Cancel = error is not null;
            Error.SetMessage(error);
            if (error is not null) ServiceBox.Focus(FocusState.Programmatic);
        }
        catch (Exception ex)
        {
            args.Cancel = true;
            Error.SetMessage(AppHost.Describe(ex));
        }
        finally
        {
            // The vault keeps its own copy.
            if (account is not null) CryptographicOperations.ZeroMemory(account.Secret);
            IsPrimaryButtonEnabled = true;
            deferral.Complete();
        }
    }

    // Null when a field needs fixing.
    private Account? Read()
    {
        var issuer = ServiceBox.Text.Trim();
        var name = NameBox.Text.Trim();
        var unnamed = issuer.Length == 0 && name.Length == 0;
        Error.SetMessage(unnamed ? "Enter a service or account name." : null);
        if (_existing is not null)
        {
            if (unnamed) { ServiceBox.Focus(FocusState.Programmatic); return null; }
            // A copy, so the list keeps its old values if saving fails.
            return new Account
            {
                Id = _existing.Id, Issuer = issuer, Name = name, Secret = (byte[])_existing.Secret.Clone(), Type = _existing.Type,
                Algorithm = _existing.Algorithm, Digits = _existing.Digits, Period = _existing.Period, Counter = _existing.Counter, CreatedUtc = _existing.CreatedUtc
            };
        }

        var validKey = Base32.TryDecode(KeyBox.Text, out var secret);
        KeyError.SetMessage(validKey ? null : KeyBox.Text.Trim().Length == 0 ? "Enter the setup key from the service." : BadKey);

        var counterBased = TypeBox.SelectedIndex == 1;
        var period = 30;
        var counter = 0L;
        var optionsError = counterBased
            ? long.TryParse(CounterBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out counter) ? null : "The counter must be a whole number."
            : int.TryParse(PeriodBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out period) && period is >= OtpGenerator.MinPeriod and <= OtpGenerator.MaxPeriod
                ? null : $"The period must be {OtpGenerator.MinPeriod} to {OtpGenerator.MaxPeriod} seconds.";
        if (unnamed) ServiceBox.Focus(FocusState.Programmatic);
        else if (!validKey) KeyBox.Focus(FocusState.Programmatic);
        else if (optionsError is not null)
        {
            Options.IsExpanded = true;
            (counterBased ? CounterBox : PeriodBox).Focus(FocusState.Programmatic);
        }
        // Last, so it scrolls into view after the focused box did.
        OptionsError.SetMessage(optionsError);
        if (unnamed || !validKey || optionsError is not null)
        {
            CryptographicOperations.ZeroMemory(secret);
            return null;
        }

        return new Account
        {
            Issuer = issuer, Name = name, Secret = secret,
            Type = counterBased ? OtpType.Hotp : OtpType.Totp,
            Algorithm = (OtpHash)AlgorithmBox.SelectedIndex,
            Digits = DigitsBox.SelectedIndex + 6,
            Period = period, Counter = counter
        };
    }

    private async Task<string?> SaveAsync(Account account)
    {
        try
        {
            if (_existing is not null)
            {
                await _host.RunVaultAsync(vault => vault.Update(account));
                return null;
            }
            var result = await _host.RunVaultAsync(vault => vault.AddRange([account]));
            return result.Added > 0 ? null : "This account is already in your list.";
        }
        catch (Exception ex) when (ex is not VaultLockedException)
        {
            return $"The change wasn't saved. {AppHost.Describe(ex)}";
        }
    }
}
