using ApexAuth.Motion;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth.Views;

// Asks for the current password, a new one, or both. Stays open and shows the message when `submit` returns one.
public sealed partial class PasswordDialog : ContentDialog
{
    private readonly bool _asksCurrent;
    private readonly bool _asksNew;
    private readonly Func<string, string, Task<string?>> _submit;

    private PasswordDialog(string title, string message, string confirmText, bool asksCurrent, bool asksNew, Func<string, string, Task<string?>> submit)
    {
        InitializeComponent();
        (_asksCurrent, _asksNew, _submit) = (asksCurrent, asksNew, submit);
        Title = title;
        Message.Text = message;
        PrimaryButtonText = confirmText;
        CurrentInput.Visibility = ViewHelpers.Visible(asksCurrent);
        NewFields.Visibility = ViewHelpers.Visible(asksNew);
        if (asksNew) CurrentInput.Header = "Current password";
    }

    public static PasswordDialog Existing(string title, string message, string confirmText, Func<string, Task<string?>> submit) =>
        new(title, message, confirmText, true, false, (current, _) => submit(current));

    public static PasswordDialog New(string title, string message, string confirmText, Func<string, Task<string?>> submit) =>
        new(title, message, confirmText, false, true, (_, next) => submit(next));

    public static PasswordDialog Change(string title, string message, string confirmText, Func<string, string, Task<string?>> submit) =>
        new(title, message, confirmText, true, true, submit);

    private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        if (_asksCurrent) CurrentInput.Focus(FocusState.Programmatic);
        else NewFields.FocusFirst();
    }

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        CurrentInput.Password = "";
        NewFields.Clear();
    }

    private async void OnSubmit(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            var error = Validate();
            if (error is null)
            {
                SetBusy(true);
                error = await _submit(CurrentInput.Password, NewFields.Password);
                SetBusy(false);
            }
            args.Cancel = error is not null;
            Error.SetMessage(error);
            if (error is null) return;
            Springs.Shake(Error);
            if (_asksCurrent)
            {
                CurrentInput.SelectAll();
                CurrentInput.Focus(FocusState.Programmatic);
            }
        }
        catch (Exception ex)
        {
            SetBusy(false);
            args.Cancel = true;
            Error.SetMessage(AppHost.Describe(ex));
        }
        finally
        {
            deferral.Complete();
        }
    }

    private string? Validate()
    {
        if (_asksCurrent && CurrentInput.Password.Length == 0) return "Enter your password.";
        return _asksNew ? NewFields.Validate() : null;
    }

    private void SetBusy(bool busy)
    {
        IsPrimaryButtonEnabled = CurrentInput.IsEnabled = NewFields.IsEnabled = !busy;
        Busy.Visibility = ViewHelpers.Visible(busy);
        if (busy) Error.SetMessage(null);
    }
}
