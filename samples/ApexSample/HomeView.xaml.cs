using System.Text;
using Apex.Design;
using Apex.Shell;
using Apex.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace ApexSample;

public sealed partial class HomeView : UserControl, IHomeView
{
    private readonly SampleHost _host;

    public HomeView(SampleHost host)
    {
        InitializeComponent();
        _host = host;
        Mark.Mark = host.Mark;
        Loaded += (_, _) =>
        {
            PaintAvatar();
            TitleBox.Focus(FocusState.Programmatic);
        };
        ActualThemeChanged += (_, _) => PaintAvatar();
    }

    public void SetActive(bool visible)
    {
        // The vault may have locked: nothing it held may stay in the view.
        Notes.Children.Clear();
        if (!visible) return;
        Ring.Run(TimeSpan.FromSeconds(30), 0.7);
        ShowNotes();
    }

    public bool GoBack() => false;

    private void ShowNotes()
    {
        Notes.Children.Clear();
        foreach (var note in _host.Vault.Items)
        {
            var delete = new Button { Content = "Delete", Style = Shared("ApexDangerButton") };
            delete.Click += (_, _) => _host.Run(async () =>
            {
                if (!await _host.ConfirmAsync("Delete this note?", $"{note.Title} will be gone for good.", "Delete", true)) return;
                if (await _host.TrySaveAsync(vault => vault.Remove(note.Id))) ShowNotes();
            });
            var card = new Border
            {
                Style = Shared("ApexCard"),
                Child = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = note.Title, Style = Shared("ApexHeadingText"), TextWrapping = TextWrapping.Wrap },
                        new TextBlock { Text = Encoding.UTF8.GetString(note.Text), Style = Shared("ApexBodyText"), TextWrapping = TextWrapping.Wrap },
                        delete
                    }
                }
            };
            Notes.Children.Add(card);
            Springs.Enter(card, delay: TimeSpan.FromMilliseconds(35 * Notes.Children.Count));
        }
    }

    private void OnAdd(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        if (string.IsNullOrWhiteSpace(TitleBox.Text)) { _host.Toast("Give the note a title first.", ToastKind.Error); return; }
        var note = new Note { Title = TitleBox.Text.Trim(), Text = Encoding.UTF8.GetBytes(TextBox.Text) };
        if (!await _host.TrySaveAsync(vault => vault.AddRange([note]))) return;
        TitleBox.Text = TextBox.Text = "";
        ShowNotes();
    });

    private void OnSettings(object sender, RoutedEventArgs e) => _host.ShowSettings();
    private void OnLock(object sender, RoutedEventArgs e) => _host.LockVault();
    private void OnInfo(object sender, RoutedEventArgs e) => _host.Toast("ToastKind.Info");
    private void OnSuccess(object sender, RoutedEventArgs e) => _host.Toast("ToastKind.Success", ToastKind.Success);
    private void OnError(object sender, RoutedEventArgs e) => _host.Toast("ToastKind.Error", ToastKind.Error);

    private void PaintAvatar()
    {
        var (fill, text) = AvatarColors.For("Apex", ActualTheme != ElementTheme.Light);
        (Avatar.Background, Letter.Foreground) = (new SolidColorBrush(fill.ToColor()), new SolidColorBrush(text.ToColor()));
    }

    private static Style Shared(string key) => (Style)Application.Current.Resources[key];
}
