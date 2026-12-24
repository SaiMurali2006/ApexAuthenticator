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
        var name = kind switch { EntryKind.Login => "login", EntryKind.Card => "card", _ => "note" };
        Title = existing is null ? $"New {name}" : $"Edit {name}";
        PrimaryButtonText = existing is null ? "Add" : "Save";
        LoginFields.Visibility = ViewHelpers.Visible(kind == EntryKind.Login);
        CardFields.Visibility = ViewHelpers.Visible(kind == EntryKind.Card);
        if (kind != EntryKind.Note)
        {
            Fields.Children.Remove(NotesBox);
            OptionFields.Children.Insert(1, NotesBox);
        }

        foreach (var box in new[] { NotesBox, CardNumberBox, SecurityCodeBox }) box.KeepPrivate(host);
        PasswordReveal.Toggled += () => PasswordInput.PasswordRevealMode = PasswordReveal.IsRevealed ? PasswordRevealMode.Visible : PasswordRevealMode.Hidden;
        Generator.Used += UseGenerated;
        if (existing is not null) Fill(EntryForm.Edit(existing));
    }

    // Set once the entry is in the vault.
    public Guid? SavedId { get; private set; }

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
        Entry? entry = null;
        try
        {
            entry = Read();
            if (entry is null) { args.Cancel = true; return; }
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
            // The vault keeps its own copy. Clear knows which fields are secret.
            if (entry is not null) new ImportedFile("", [entry], 0, 0).Clear();
            IsPrimaryButtonEnabled = true;
            deferral.Complete();
        }
    }

    // Null when a field needs fixing.
    private Entry? Read()
    {
        var form = EntryForm.Read(new EntryDraft
        {
            Kind = _kind,
            Title = TitleBox.Text,
            Folder = FolderBox.Text,
            Favourite = FavouriteBox.IsChecked == true,
            // WinUI ends a line with a carriage return only.
            Notes = NotesBox.Text.ReplaceLineEndings("\n"),
            User = UserBox.Text,
            Password = PasswordInput.Password,
            Websites = WebsitesBox.Text.ReplaceLineEndings("\n"),
            Holder = HolderBox.Text,
            CardNumber = CardNumberBox.Text,
            Expiry = ExpiryBox.Text,
            SecurityCode = SecurityCodeBox.Text
        }, _existing, DateTime.UtcNow);

        SaveError.SetMessage(null);
        TextBox? first = null;
        Show(ExpiryError, form.ExpiryError, ExpiryBox);
        Show(CardError, form.CardError, CardNumberBox);
        Show(WebsiteError, form.WebsiteError, WebsitesBox);
        Show(TitleError, form.TitleError, TitleBox);
        first?.Focus(FocusState.Programmatic);
        return form.Entry;

        void Show(TextBlock message, string? error, TextBox box)
        {
            message.SetMessage(error);
            if (error is not null) first = box;
        }
    }

    // Null when it worked, otherwise what to tell the user.
    private async Task<string?> SaveAsync(Entry entry)
    {
        const string failed = "This wasn't saved. Check that the disk isn't full, then try again.";
        if (_existing is not null) return await _host.TrySaveAsync(vault => vault.Update(entry)) ? null : failed;

        var result = default(ImportResult);
        if (!await _host.TrySaveAsync(vault => result = vault.AddRange([entry]))) return failed;
        return result.Added > 0 ? null : UserText.Describe(result, _host.App.Item);
    }
}
