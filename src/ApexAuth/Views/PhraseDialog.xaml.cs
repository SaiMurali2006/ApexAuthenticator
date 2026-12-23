using ApexAuth.Core.Security;
using ApexAuth.Motion;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth.Views;

// Asks for the recovery phrase, and with `setPassword` for a new master password after that.
// Stays open and shows the message when either function returns one.
public sealed partial class PhraseDialog : ContentDialog
{
    private readonly Func<RecoveryPhrase, Task<string?>> _submit;
    private readonly Func<RecoveryPhrase, string, Task<string?>>? _setPassword;
    // Set once the words are accepted.
    private RecoveryPhrase? _phrase;
    private bool _closed;

    public PhraseDialog(string title, string message, string confirmText, Func<RecoveryPhrase, Task<string?>> submit,
        Func<RecoveryPhrase, string, Task<string?>>? setPassword = null)
    {
        InitializeComponent();
        (_submit, _setPassword) = (submit, setPassword);
        Title = title;
        Message.Text = message;
        PrimaryButtonText = confirmText;
        WordsInput.KeepPrivate();
    }

    private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args) => WordsInput.Focus(FocusState.Programmatic);

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        _closed = true;
        _phrase?.Dispose();
        WordsInput.Text = "";
        NewFields.Clear();
    }

    private async void OnSubmit(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            var askPassword = _phrase is null && _setPassword is not null;
            SetBusy(true);
            var error = _phrase is null ? await SubmitWordsAsync() : NewFields.Validate() ?? await _setPassword!(_phrase, NewFields.Password);
            SetBusy(false);
            args.Cancel = error is not null || askPassword;
            if (error is not null) Fail(error);
            else if (askPassword) AskPassword();
        }
        catch (Exception ex)
        {
            SetBusy(false);
            args.Cancel = true;
            Fail(AppHost.Describe(ex));
        }
        finally
        {
            deferral.Complete();
        }
    }

    private async Task<string?> SubmitWordsAsync()
    {
        RecoveryPhrase phrase;
        try
        {
            phrase = RecoveryPhrase.Parse(WordsInput.Text);
        }
        catch (FormatException ex)
        {
            return ex.Message;
        }

        var error = await _submit(phrase);
        if (error is null && _setPassword is not null && !_closed) _phrase = phrase;
        else phrase.Dispose();
        return error;
    }

    private void AskPassword()
    {
        Title = "Choose a new password";
        Message.Text = "Your words are right. Now choose a new master password.";
        PrimaryButtonText = "Save";
        WordsInput.Text = "";
        WordsInput.Visibility = Visibility.Collapsed;
        NewFields.Visibility = Visibility.Visible;
        Springs.Enter(NewFields);
        NewFields.FocusFirst();
    }

    private void Fail(string message)
    {
        Error.SetMessage(message);
        Springs.Shake(Error);
        if (_phrase is null) WordsInput.Focus(FocusState.Programmatic);
        else NewFields.FocusFirst();
    }

    private void SetBusy(bool busy)
    {
        IsPrimaryButtonEnabled = WordsInput.IsEnabled = NewFields.IsEnabled = !busy;
        // The dialog can't close until the work is done.
        if (GetTemplateChild("CloseButton") is Button cancel) cancel.IsEnabled = !busy;
        Busy.Visibility = ViewHelpers.Visible(busy);
        if (busy) Error.SetMessage(null);
    }
}
