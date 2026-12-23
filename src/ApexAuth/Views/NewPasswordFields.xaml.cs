using ApexAuth.Core.Security;
using ApexAuth.Core.Vault;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace ApexAuth.Views;

// Password, strength meter and repeat box, used wherever a new master password is chosen.
public sealed partial class NewPasswordFields : UserControl
{
    public NewPasswordFields() => InitializeComponent();

    public event Action? Submitted;

    public string Header { set => PasswordInput.Header = value; }
    public string Password => PasswordInput.Password;

    // Null when the password may be used, otherwise what to change.
    public string? Validate()
    {
        if (PasswordInput.Password.Length < VaultService.MinPasswordLength)
            return $"Use at least {VaultService.MinPasswordLength} characters.";
        if (PasswordStrength.Evaluate(PasswordInput.Password).Level <= StrengthLevel.Weak)
            return "That password is easy to guess. Try four or more random words.";
        if (PasswordInput.Password != RepeatInput.Password)
            return "The two passwords don't match.";
        return null;
    }

    public void Clear() => PasswordInput.Password = RepeatInput.Password = "";

    public void FocusFirst() => PasswordInput.Focus(FocusState.Programmatic);

    private void OnPasswordChanged(object sender, RoutedEventArgs e) =>
        Meter.Update(PasswordStrength.Evaluate(PasswordInput.Password));

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        if (ReferenceEquals(sender, PasswordInput) && RepeatInput.Password.Length == 0)
        {
            e.Handled = true;
            RepeatInput.Focus(FocusState.Keyboard);
        }
        else
        {
            Submitted?.Invoke();
        }
    }
}
