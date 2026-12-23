using System.Globalization;
using System.Security.Cryptography;
using Apex.App;
using Apex.Otp;
using Apex.UI;
using Apex.Vault;
using ApexAuth.Core;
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

    private void OnKeyLostFocus(object sender, RoutedEventArgs e) => KeyError.SetMessage(AccountForm.FindKeyProblem(KeyBox.Text));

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
            Error.SetMessage(UserText.Describe(ex));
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
        var form = _existing is not null
            ? AccountForm.Rename(_existing, ServiceBox.Text, NameBox.Text)
            : AccountForm.ReadNew(ServiceBox.Text, NameBox.Text, KeyBox.Text, TypeBox.SelectedIndex == 1 ? OtpType.Hotp : OtpType.Totp,
                (OtpHash)AlgorithmBox.SelectedIndex, DigitsBox.SelectedIndex + OtpGenerator.MinDigits, PeriodBox.Text, CounterBox.Text);

        Error.SetMessage(form.NameError);
        KeyError.SetMessage(form.KeyError);
        if (form.NameError is not null) ServiceBox.Focus(FocusState.Programmatic);
        else if (form.KeyError is not null) KeyBox.Focus(FocusState.Programmatic);
        else if (form.OptionsError is not null)
        {
            Options.IsExpanded = true;
            (TypeBox.SelectedIndex == 1 ? CounterBox : PeriodBox).Focus(FocusState.Programmatic);
        }
        // Last, so it scrolls into view after the focused box did.
        OptionsError.SetMessage(form.OptionsError);
        return form.Account;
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
            return UserText.NotSaved(ex);
        }
    }
}
