using System.Text;
using Apex.Shell;
using Apex.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexSample;

public sealed partial class HomeView : UserControl, IHomeView
{
    private readonly SampleHost _host;
    private Dictionary<Guid, Note> _notes = [];
    private StyleGuide? _guide;

    public HomeView(SampleHost host)
    {
        InitializeComponent();
        _host = host;
        List.Matches = (id, search) => (WithText.IsChecked != true || _notes[id].Text.Length > 0) && _notes[id].Title.Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase);
        List.SettingsRequested += host.ShowSettings;
        List.LockRequested += host.LockVault;
        Loaded += (_, _) => List.FocusStart();
    }

    public void SetActive(bool visible)
    {
        if (visible) ShowNotes();
    }

    public bool GoBack()
    {
        if (_guide is null) return List.ClearSearch();
        Root.Children.Remove(_guide);
        _guide = null;
        List.Visibility = Visibility.Visible;
        List.FocusStart();
        return true;
    }

    public void ShowGuide()
    {
        if (_guide is not null) return;
        _guide = new StyleGuide(_host, () => GoBack());
        List.Visibility = Visibility.Collapsed;
        Root.Children.Add(_guide);
        Springs.Enter(_guide);
    }

    private void ShowNotes(Guid? edited = null)
    {
        _notes = _host.Vault.Items.ToDictionary(note => note.Id);
        List.Show([.. _host.Vault.Items.Select(note => note.Id)], CreateCard);
        if (edited is { } id) List.Renew(id);
    }

    private ItemCard CreateCard(Guid id)
    {
        var note = _notes[id];
        var card = new ItemCard(id);
        card.SetText(note.Title, Encoding.UTF8.GetString(note.Text));
        card.Invoked += _ => Edit(note);
        card.MenuItems = () =>
        [
            new("Edit", "\uE70F", () => Edit(note)),
            new("Delete", "\uE74D", () => Delete(note), Destructive: true, StartsGroup: true),
        ];
        return card;
    }

    private void OnAdd() => _host.Run(async () =>
    {
        var note = new Note();
        if (await _host.ShowDialogAsync(new NoteDialog(note)) == ContentDialogResult.Primary && await _host.TrySaveAsync(vault => vault.AddRange([note]))) ShowNotes();
    });

    private void OnAdd(object sender, RoutedEventArgs e) => OnAdd();

    private void Edit(Note note) => _host.Run(async () =>
    {
        var changed = new Note { Id = note.Id, Title = note.Title, Text = note.Text };
        if (await _host.ShowDialogAsync(new NoteDialog(changed)) == ContentDialogResult.Primary && await _host.TrySaveAsync(vault => vault.Update(changed))) ShowNotes(note.Id);
    });

    private void Delete(Note note) => _host.Run(async () =>
    {
        if (!await _host.ConfirmAsync("Delete this note?", $"{note.Title} will be gone for good.", "Delete", true)) return;
        if (await _host.TrySaveAsync(vault => vault.Remove(note.Id))) ShowNotes();
    });

    private void OnMoved(Guid id, int index) => _host.Run(async () =>
    {
        if (!await _host.TrySaveAsync(vault => vault.Move(id, index))) ShowNotes();
    });

    private void OnFilter(object sender, RoutedEventArgs e)
    {
        List.FilterActive = WithText.IsChecked == true;
        List.Refilter();
    }

    private void OnGuide(object sender, RoutedEventArgs e) => ShowGuide();
}
