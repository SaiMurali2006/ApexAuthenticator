using System.Text;
using Apex.Design;
using Apex.Shell;
using Apex.UI;
using ApexPass.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Views;

// Kept alive while the vault is unlocked, so search text and scroll position survive a visit to settings.
public sealed partial class HomeView : UserControl, IHomeView
{
    private const string AllFolders = "All folders";
    private static readonly (string Name, EntryKind? Kind)[] Kinds = [("All", null), ("Logins", EntryKind.Login), ("Cards", EntryKind.Card), ("Notes", EntryKind.Note)];

    private readonly AppHost _host;
    private readonly ImportFlow _import;
    private Dictionary<Guid, Entry> _entries = [];
    // When each entry on screen was last changed. The check-up in Settings can change one behind this view.
    private readonly Dictionary<Guid, DateTime> _shown = [];
    private EntryFilter _filter = new();

    public HomeView(AppHost host)
    {
        InitializeComponent();
        _host = host;
        _import = new ImportFlow(host, () => Sync());
        List.Matches = (id, search) => EntrySearch.Matches(_entries[id], search, _filter);
        List.FilterInTheWay += () => Choose(new EntryFilter());
        List.SettingsRequested += host.ShowSettings;
        List.LockRequested += host.LockVault;
        Loaded += (_, _) => List.FocusStart();
    }

    // The list shows no secrets, so there is nothing to take off the screen.
    public void SetActive(bool visible)
    {
        if (visible) Sync();
    }

    public bool GoBack()
    {
        if (List.ClearSearch()) return true;
        if (_filter == new EntryFilter()) return false;
        Choose(new EntryFilter());
        return true;
    }

    // Matches the list to the vault. The card of `edited` is made again, and so is any that changed meanwhile.
    private void Sync(Guid? edited = null)
    {
        var sorted = EntrySearch.Sorted(_host.Vault.Items);
        _entries = sorted.ToDictionary(entry => entry.Id);
        ShowFilters();
        List.Show([.. sorted.Select(entry => entry.Id)], CreateCard);
        foreach (var entry in sorted)
        {
            if (entry.Id == edited || (_shown.TryGetValue(entry.Id, out var changed) && changed != entry.ChangedUtc)) List.Renew(entry.Id);
            _shown[entry.Id] = entry.ChangedUtc;
        }
    }

    // Cards

    private ItemCard CreateCard(Guid id)
    {
        var entry = _entries[id];
        var card = new ItemCard(id) { MenuItems = () => MenuFor(id) };
        card.SetText(entry.Title, entry.Subtitle);
        card.Favourite = entry.Favourite;
        card.Invoked += Use;
        if (entry is { Kind: EntryKind.Login, User.Length: > 0 }) card.Trailing = CopyUserButton(card, entry);
        return card;
    }

    private Button CopyUserButton(ItemCard card, Entry entry)
    {
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["ApexIconButton"],
            Content = new FontIcon { Glyph = "\uE77B", Style = (Style)Application.Current.Resources["ApexIcon"] }
        };
        AutomationProperties.SetName(button, $"Copy user name for {entry.Title}");
        ToolTipService.SetToolTip(button, "Copy user name");
        button.Click += (_, _) => Copy(card.Id, entry => entry.User, "User name copied");
        return button;
    }

    private IReadOnlyList<ItemAction> MenuFor(Guid id)
    {
        var entry = _entries[id];
        var actions = new List<ItemAction>();
        if (entry.Password.Length > 0) actions.Add(new("Copy password", "\uE8D7", () => Copy(id, entry => entry.Password, "Password copied")));
        if (entry.User.Length > 0) actions.Add(new("Copy user name", "\uE77B", () => Copy(id, entry => entry.User, "User name copied")));
        if (entry.CardNumber.Length > 0) actions.Add(new("Copy card number", "\uE8C7", () => Copy(id, entry => entry.CardNumber, "Card number copied")));
        if (entry.SecurityCode.Length > 0) actions.Add(new("Copy security code", "\uE8D7", () => Copy(id, entry => entry.SecurityCode, "Security code copied")));
        actions.Add(new("Show details", "\uE946", () => _host.Run(() => ShowDetailsAsync(id)), StartsGroup: actions.Count > 0));
        actions.Add(new("Edit", "\uE70F", () => _host.Run(() => EditAsync(id))));
        actions.Add(entry.Favourite
            ? new("Remove from favourites", "\uE8D9", () => _host.Run(() => SetFavouriteAsync(id, false)))
            : new("Add to favourites", "\uE734", () => _host.Run(() => SetFavouriteAsync(id, true))));
        actions.Add(new("Delete", "\uE74D", () => _host.Run(() => DeleteAsync(id)), Destructive: true, StartsGroup: true));
        return actions;
    }

    // A click copies what the entry is for. Without that, it opens.
    private void Use(ItemCard card)
    {
        var (id, entry) = (card.Id, _entries[card.Id]);
        if (entry.Password.Length > 0) Copy(id, now => now.Password, "Password copied");
        else if (entry.CardNumber.Length > 0) Copy(id, now => now.CardNumber, "Card number copied");
        else _host.Run(() => ShowDetailsAsync(id));
    }

    private void Copy(Guid id, Func<Entry, byte[]> secret, string done) => Copy(id, done, entry => _host.TryCopy(secret(entry)));
    private void Copy(Guid id, Func<Entry, string> text, string done) => Copy(id, done, entry => _host.TryCopy(text(entry)));

    // What a card or an open menu was made from may be wiped by now. So here, and below, the entry comes fresh from the vault.
    private void Copy(Guid id, string done, Func<Entry, bool> copy)
    {
        if (_host.Vault.Get(id) is not { } entry || !copy(entry)) return;
        if (List.Cards.FirstOrDefault(card => card.Id == id) is { } card) card.ShowCopied(done);
        else _host.Toast(done + ".", ToastKind.Success);
    }

    // Opening and changing

    private async Task ShowDetailsAsync(Guid id)
    {
        if (_host.Vault.Get(id) is { } entry && await _host.OpenEntryAsync(entry)) Sync(id);
    }

    private async Task AddAsync(EntryKind kind)
    {
        if (await _host.ShowDialogAsync(new EntryDialog(_host, kind)) == ContentDialogResult.Primary) Sync();
    }

    private async Task EditAsync(Guid id)
    {
        if (_host.Vault.Get(id) is { } entry && await _host.ShowDialogAsync(new EntryDialog(_host, entry)) == ContentDialogResult.Primary) Sync(id);
    }

    private async Task SetFavouriteAsync(Guid id, bool favourite)
    {
        if (await _host.TrySaveAsync(vault => vault.SetFavourite(id, favourite))) Sync(id);
    }

    private async Task DeleteAsync(Guid id)
    {
        if (_host.Vault.Get(id) is not { } entry) return;
        var confirmed = await _host.ConfirmAsync($"Delete {entry.Title}?", $"{entry.Title} and its old passwords will be gone. Deleting can't be undone.", "Delete", true);
        if (confirmed && await _host.TrySaveAsync(vault => vault.Remove(id))) Sync();
    }

    // Filters

    // Only offers what would narrow this vault down.
    private void ShowFilters()
    {
        var kinds = _entries.Values.Select(entry => entry.Kind).ToHashSet();
        var folders = EntrySearch.Folders(_entries.Values);
        _filter = new(
            _filter.Kind is { } kind && kinds.Contains(kind) ? kind : null,
            folders.FirstOrDefault(folder => folder.Equals(_filter.Folder, StringComparison.CurrentCultureIgnoreCase)));

        var choices = kinds.Count > 1 ? Kinds.Where(choice => choice.Kind is not { } one || kinds.Contains(one)).ToList() : [];
        if (!KindChoices.Children.Cast<RadioButton>().Select(button => (string)button.Content).SequenceEqual(choices.Select(choice => choice.Name)))
        {
            KindChoices.Children.Clear();
            foreach (var (name, only) in choices) KindChoices.Children.Add(CreateChoice(name, only));
        }
        string[] places = folders.Count > 0 ? [AllFolders, .. folders] : [];
        if (FolderBox.ItemsSource is not string[] shown || !shown.SequenceEqual(places)) FolderBox.ItemsSource = places;

        KindScroller.Visibility = ViewHelpers.Visible(choices.Count > 0);
        FolderBox.Visibility = ViewHelpers.Visible(places.Length > 0);
        Filters.Visibility = ViewHelpers.Visible(choices.Count > 0 || places.Length > 0);
        // On its own it fills the row.
        Grid.SetColumn(FolderBox, choices.Count > 0 ? 1 : 0);
        ApplyFilter();
    }

    private RadioButton CreateChoice(string name, EntryKind? only)
    {
        var button = new RadioButton { Content = name, Tag = only, GroupName = "Kind", Style = (Style)Application.Current.Resources["ApexSegment"] };
        // Not Click: the arrow keys choose too.
        button.Checked += (_, _) => Choose(_filter with { Kind = only });
        return button;
    }

    private void OnFolderChosen(object sender, SelectionChangedEventArgs e)
    {
        // Nothing is selected while the list of folders changes.
        if (FolderBox.SelectedIndex >= 0) Choose(_filter with { Folder = FolderBox.SelectedIndex == 0 ? null : (string)FolderBox.SelectedItem });
    }

    private void Choose(EntryFilter filter)
    {
        if (filter == _filter) return;
        _filter = filter;
        ApplyFilter();
        List.Refilter();
    }

    private void ApplyFilter()
    {
        List.FilterActive = _filter != new EntryFilter();
        foreach (RadioButton button in KindChoices.Children) button.IsChecked = (EntryKind?)button.Tag == _filter.Kind;
        // By place, because someone could name a folder "All folders".
        if (FolderBox.ItemsSource is string[] { Length: > 0 } places) FolderBox.SelectedIndex = _filter.Folder is { } folder ? Array.IndexOf(places, folder, 1) : 0;
    }

    // Toolbar

    private void OnAddLogin(object sender, RoutedEventArgs e) => _host.Run(() => AddAsync(EntryKind.Login));
    private void OnAddCard(object sender, RoutedEventArgs e) => _host.Run(() => AddAsync(EntryKind.Card));
    private void OnAddNote(object sender, RoutedEventArgs e) => _host.Run(() => AddAsync(EntryKind.Note));
    private void OnImport(object sender, RoutedEventArgs e) => _host.Run(_import.RunAsync);
    private void OnGenerate(object sender, RoutedEventArgs e) => _host.Run(() => _host.ShowDialogAsync(new GeneratorDialog(_host)));
}
