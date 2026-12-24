using System.Text;
using Apex.UI;
using ApexPass.Controls;
using ApexPass.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Views;

// Everything in one entry, to read and to copy. Secrets become text only when the user shows or copies them.
public sealed partial class EntryDetailsDialog : ContentDialog
{
    // Always the same number, so it doesn't tell how long the secret is.
    private const string Hidden = "••••••••••";

    private readonly AppHost _host;

    public EntryDetailsDialog(AppHost host, Entry entry)
    {
        InitializeComponent();
        _host = host;
        Title = entry.Title;

        AddText("User name", entry.User);
        AddSecret(Fields, "Password", "password", entry.Password);
        foreach (var website in entry.Websites) AddText("Website", website);
        AddText("Name on the card", entry.Holder);
        AddSecret(Fields, "Card number", "card number", entry.CardNumber, groups: true);
        AddText("Valid until", entry.Expiry);
        AddSecret(Fields, "Security code", "security code", entry.SecurityCode);
        AddNotes(entry.Notes);
        AddText("Folder", entry.Folder);
        Fields.Visibility = ViewHelpers.Visible(Fields.Children.Count > 0);
        Nothing.Visibility = ViewHelpers.Visible(Fields.Children.Count == 0);

        OldPasswords.Header = $"Old passwords ({entry.OldPasswords.Count})";
        OldPasswords.Visibility = ViewHelpers.Visible(entry.OldPasswords.Count > 0);
        foreach (var old in entry.OldPasswords)
        {
            var date = $"{old.ReplacedUtc.ToLocalTime():d}";
            AddSecret(OldFields, $"Replaced on {date}", $"password replaced on {date}", old.Password);
        }
    }

    public bool EditRequested { get; private set; }

    private void OnEdit(ContentDialog sender, ContentDialogButtonClickEventArgs args) => EditRequested = true;

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        Fields.Children.Clear();
        OldFields.Children.Clear();
    }

    private void AddText(string label, string value)
    {
        if (value.Length == 0) return;
        var text = new TextBlock { Text = value, Style = Shared("ApexBodyText") };
        AddRow(Fields, label, text, new CopyButton(label.ToLowerInvariant(), () => _host.TryCopy(value)));
    }

    private void AddNotes(byte[] notes)
    {
        if (notes.Length == 0) return;
        // A text block can be selectable too, but would copy to the clipboard history.
        var text = new TextBox { Style = Shared("ApexTextBox"), IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        // After AcceptsReturn: before it, the box keeps only the first line.
        text.Text = TextOf(notes);
        AutomationProperties.SetName(text, "Notes");
        text.KeepPrivate(_host);
        AddRow(Fields, "Notes", text, new CopyButton("notes", () => _host.TryCopy(TextOf(notes))));
    }

    private void AddSecret(Panel panel, string label, string subject, byte[] secret, bool groups = false)
    {
        if (secret.Length == 0) return;
        var text = new TextBlock { Text = Hidden, Style = (Style)Resources["Secret"] };
        var reveal = new RevealButton { Subject = subject };
        reveal.Toggled += () =>
        {
            text.Text = !reveal.IsRevealed ? Hidden : groups ? string.Join(' ', TextOf(secret).Chunk(4).Select(group => new string(group))) : TextOf(secret);
            Describe();
        };
        Describe();
        AddRow(panel, label, text, reveal, new CopyButton(subject, () => _host.TryCopy(TextOf(secret))));

        // Without a name of its own, a text block hands its text to every program that reads the screen's structure.
        void Describe() => AutomationProperties.SetName(text, $"{label}, {(reveal.IsRevealed ? "shown" : "hidden")}");
    }

    private static void AddRow(Panel panel, string label, UIElement value, params Button[] buttons)
    {
        var row = new Grid { ColumnSpacing = 4, ColumnDefinitions = { new ColumnDefinition() } };
        row.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = label, Style = Shared("ApexCaptionText") }, value }
        });
        foreach (var button in buttons)
        {
            button.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(button, row.ColumnDefinitions.Count);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(button);
        }
        panel.Children.Add(row);
    }

    private static string TextOf(byte[] secret) => Encoding.UTF8.GetString(secret);

    private static Style Shared(string key) => (Style)Application.Current.Resources[key];
}
