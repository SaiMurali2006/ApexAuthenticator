using Apex.App;
using Apex.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Apex.Shell;

// Asks for the password, and for a new one when changing it. Stays open and shows the message when `submit` returns one.
public sealed partial class PasswordDialog : ContentDialog
{
    private readonly bool _asksNew;
    private readonly Func<string, string, Task<string?>> _submit;

    private PasswordDialog(string title, string message, string confirmText, bool asksNew, Func<string, string, Task<string?>> submit)
    {
        InitializeComponent();
        (_asksNew, _submit) = (asksNew, submit);
        Title = title;
        Message.Text = message;
        PrimaryButtonText = confirmText;
        NewFields.Visibility = ViewHelpers.Visible(asksNew);
        if (asksNew) CurrentInput.Header = "Current password";
    }

    // True when the user followed the link offered by `offerPhrase` instead of entering the password.
    public bool PhraseChosen { get; private set; }

    public static PasswordDialog Existing(string title, string message, string confirmText, Func<string, Task<string?>> submit, bool offerPhrase = false) =>
        new(title, message, confirmText, false, (current, _) => submit(current)) { PhraseLink = { Visibility = ViewHelpers.Visible(offerPhrase) } };


    public static PasswordDialog Change(string title, string message, string confirmText, Func<string, string, Task<string?>> submit) =>
        new(title, message, confirmText, true, submit);

    private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args) => CurrentInput.Focus(FocusState.Programmatic);

    private void OnUsePhrase(object sender, RoutedEventArgs e)
    {
        PhraseChosen = true;
        Hide();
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
            CurrentInput.SelectAll();
            CurrentInput.Focus(FocusState.Programmatic);
        }
        catch (Exception ex)
        {
            SetBusy(false);
            args.Cancel = true;
            Error.SetMessage(UserText.Describe(ex));
        }
        finally
        {
            deferral.Complete();
        }
    }

    private string? Validate()
    {
        if (CurrentInput.Password.Length == 0) return "Enter your password.";
        return _asksNew ? NewFields.Validate() : null;
    }

    private void SetBusy(bool busy)
    {
        IsPrimaryButtonEnabled = CurrentInput.IsEnabled = NewFields.IsEnabled = PhraseLink.IsEnabled = !busy;
        // The dialog can't close until the work is done.
        if (GetTemplateChild("CloseButton") is Button cancel) cancel.IsEnabled = !busy;
        Busy.Visibility = ViewHelpers.Visible(busy);
        if (busy) Error.SetMessage(null);
    }
}
