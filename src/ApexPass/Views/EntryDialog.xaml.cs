using Apex.App;
using Apex.UI;
using Apex.Vault;
using ApexPass.Controls;
using ApexPass.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Views;

// Adds or edits a login, card or note. Saves before it closes, so a failure loses no input.
public sealed partial class EntryDialog : ContentDialog
{
    private readonly AppHost _host;
    private readonly EntryKind _kind;
    private readonly Entry? _existing;
    private readonly IReadOnlyList<string> _folders;
    // What these two boxes were given and what they made of it: a password box keeps only the first line, and a text box changes line ends.
    // Saving must not change what nobody touched.
    private (string Given, string Shown) _password = ("", ""), _notes = ("", "");

    public EntryDialog(AppHost host, EntryKind kind) : this(host, kind, null)
    {
    }

    public EntryDialog(AppHost host, Entry entry) : this(host, entry.Kind, entry)
    {
    }

    private EntryDialog(AppHost host, EntryKind kind, Entry? existing)
    {
        InitializeComponent();
        (_host, _kind, _existing) = (host, kind, existing);
        _folders = EntrySearch.Folders(host.Vault.Items);
        Title = existing is null ? $"New {KindName}" : $"Edit {KindName}";
        PrimaryButtonText = existing is null ? "Add" : "Save";
        LoginFields.Visibility = ViewHelpers.Visible(kind == EntryKind.Login);
        CardFields.Visibility = ViewHelpers.Visible(kind == EntryKind.Card);
        if (kind != EntryKind.Note)
        {
            Fields.Children.Remove(NotesBox);
            OptionFields.Children.Insert(1, NotesBox);
        }

        foreach (var box in new[] { UserBox, WebsitesBox, HolderBox, CardNumberBox, ExpiryBox, SecurityCodeBox, NotesBox }) box.KeepPrivate(host);
        PasswordReveal.Toggled += revealed => PasswordInput.PasswordRevealMode = revealed ? PasswordRevealMode.Visible : PasswordRevealMode.Hidden;
        Generator.Used += UseGenerated;
        if (existing is not null) Fill(EntryForm.Edit(existing));
    }

    // Set once the entry is in the vault.
    public Guid? SavedId { get; private set; }

    private string KindName => _kind switch { EntryKind.Login => "login", EntryKind.Card => "card", _ => "note" };

    private void Fill(EntryDraft draft)
    {
        TitleBox.Text = draft.Title;
        UserBox.Text = draft.User;
        PasswordInput.Password = draft.Password;
        WebsitesBox.Text = draft.Websites;
        HolderBox.Text = draft.Holder;
        CardNumberBox.Text = draft.CardNumber;
        ExpiryBox.Text = draft.Expiry;
        SecurityCodeBox.Text = draft.SecurityCode;
        NotesBox.Text = draft.Notes;
        FolderBox.Text = draft.Folder;
        FavouriteBox.IsChecked = draft.Favourite;
        _password = (draft.Password, PasswordInput.Password);
        _notes = (draft.Notes, NotesBox.Text);
        // Nothing that is filled in stays out of sight.
        Options.IsExpanded = draft.Folder.Length > 0 || (_kind != EntryKind.Note && draft.Notes.Length > 0);
    }

    private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        TitleBox.Focus(FocusState.Programmatic);
        TitleBox.Select(TitleBox.Text.Length, 0);
    }

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        PasswordInput.Password = "";
        _password = _notes = ("", "");
        Generator.Clear();
        CardNumberBox.Text = SecurityCodeBox.Text = NotesBox.Text = "";
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        Meter.Visibility = ViewHelpers.Visible(PasswordInput.Password.Length > 0);
        if (PasswordInput.Password.Length > 0) Meter.Update(PasswordStrength.Evaluate(PasswordInput.Password));
    }

    private void UseGenerated(string password)
    {
        PasswordInput.Password = password;
        PasswordReveal.IsRevealed = true;
        GeneratorArea.IsExpanded = false;
        PasswordInput.Focus(FocusState.Programmatic);
    }

    private void OnFolderFocus(object sender, RoutedEventArgs e) => SuggestFolders();

    private void OnFolderChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) SuggestFolders();
    }

    private void SuggestFolders()
    {
        var typed = FolderBox.Text.Trim();
        var matches = _folders.Where(folder => folder.Contains(typed, StringComparison.CurrentCultureIgnoreCase) && folder != typed).ToList();
        FolderBox.ItemsSource = matches;
        FolderBox.IsSuggestionListOpen = matches.Count > 0;
    }

    private async void OnSubmit(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        EntryForm? form = null;
        try
        {
            form = Read();
            if (form.Entry is not { } entry) { args.Cancel = true; return; }
            IsPrimaryButtonEnabled = false;
            var error = await SaveAsync(entry);
            args.Cancel = error is not null;
            SaveError.SetMessage(error);
            if (error is null) SavedId = entry.Id;
        }
        catch (Exception ex)
        {
            args.Cancel = true;
            SaveError.SetMessage(UserText.Describe(ex));
        }
        finally
        {
            form?.Clear();
            IsPrimaryButtonEnabled = true;
            deferral.Complete();
        }
    }

    private EntryForm Read()
    {
        var form = EntryForm.Read(new EntryDraft
        {
            Kind = _kind,
            Title = TitleBox.Text,
            Folder = FolderBox.Text,
            Favourite = FavouriteBox.IsChecked == true,
            // WinUI ends a line with a carriage return only.
            Notes = NotesBox.Text == _notes.Shown ? _notes.Given : NotesBox.Text.ReplaceLineEndings("\n"),
            User = UserBox.Text,
            Password = PasswordInput.Password == _password.Shown ? _password.Given : PasswordInput.Password,
            Websites = WebsitesBox.Text,
            Holder = HolderBox.Text,
            CardNumber = CardNumberBox.Text,
            Expiry = ExpiryBox.Text,
            SecurityCode = SecurityCodeBox.Text
        }, _existing, DateTime.UtcNow);

        SaveError.SetMessage(null);
        TextBox? first = null;
        // From the bottom up, so that the topmost message is the one that scrolls into view and gets the cursor.
        Show(ExpiryError, form.ExpiryError, ExpiryBox);
        Show(SecurityCodeError, form.SecurityCodeError, SecurityCodeBox);
        Show(CardError, form.CardError, CardNumberBox);
        Show(WebsiteError, form.WebsiteError, WebsitesBox);
        Show(TitleError, form.TitleError, TitleBox);
        first?.Focus(FocusState.Programmatic);
        return form;

        void Show(TextBlock message, string? error, TextBox box)
        {
            message.SetMessage(error);
            if (error is not null) first = box;
        }
    }

    // Null when it worked, otherwise what to tell the user. Caught in here, because the toast for a failed save would be hidden behind this dialog.
    private async Task<string?> SaveAsync(Entry entry)
    {
        string? error = null;
        var ran = await _host.TrySaveAsync(vault =>
        {
            try
            {
                if (_existing is not null) vault.Update(entry);
                else if (vault.AddRange([entry]).Added == 0) error = $"This {KindName} is already in your list.";
            }
            catch (Exception ex) when (ex is not VaultLockedException)
            {
                error = UserText.NotSaved(ex);
            }
        });
        return ran ? error : UserText.Describe(new VaultLockedException());
    }
}
