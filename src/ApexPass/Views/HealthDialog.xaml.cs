using Apex.App;
using Apex.Design;
using Apex.UI;
using Apex.Vault;
using ApexPass.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace ApexPass.Views;

// Weak, reused and old passwords, as titles to choose from. Never shows a password.
public sealed partial class HealthDialog : ContentDialog
{
    private const int FirstRows = 4, MoreRows = 20;

    private readonly AppHost _host;

    public HealthDialog(AppHost host)
    {
        InitializeComponent();
        _host = host;
    }

    // The entry to open, or null when the user closed the dialog.
    public Guid? Chosen { get; private set; }

    private async void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        try
        {
            // The runner keeps the vault from wiping the passwords while they are being compared.
            var check = _host.RunVaultAsync(vault => PasswordHealth.Check(vault.Items, DateTime.UtcNow));
            // The result changes the height of the dialog, which would jump while it's still opening.
            await Task.Delay(TimeSpan.FromMilliseconds(Motion.Grow.SettleMs));
            Show(await check);
        }
        catch (VaultLockedException)
        {
            // Locking closed the dialog.
        }
        catch (Exception ex)
        {
            Checking.Visibility = Visibility.Collapsed;
            Error.SetMessage(UserText.Describe(ex));
        }
    }

    private void Show(HealthReport report)
    {
        Checking.Visibility = Visibility.Collapsed;
        if (report.NothingToFix)
        {
            AllClearText.Text = $"{report.AllClear} {report.AgeNote}".TrimEnd();
            AllClear.Visibility = Visibility.Visible;
            Springs.Enter(AllClear);
            FrameworkElementAutomationPeer.CreatePeerForElement(AllClearText).RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, AllClearText.Text, "ApexHealth");
            return;
        }

        AddSection("Weak", "Easy to guess. Change these first.", report.Weak, entry => RowFor(entry, entry.Subtitle));
        AddSection("Reused", "If one site loses it, the others are open too.", report.Reused, GroupOf);
        AddSection("Old", "Not changed for a long time.", report.Old, entry => RowFor(entry, $"Last changed on {entry.PasswordChangedUtc.ToLocalTime():d}"));
        Sections.Visibility = Visibility.Visible;
        // Not SetMessage, which would scroll past the lists.
        AgeNote.Text = report.AgeNote ?? "";
        AgeNote.Visibility = ViewHelpers.Visible(report.AgeNote is not null);
    }

    private void AddSection<T>(string title, string explanation, IReadOnlyList<T> found, Func<T, UIElement> create)
    {
        if (found.Count == 0) return;
        var heading = Line(title, "ApexHeadingText");
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        var rows = new StackPanel { Spacing = 8 };
        AddRows(rows, found, create, FirstRows);
        var section = new StackPanel { Spacing = 8, Children = { new StackPanel { Children = { heading, Line(explanation, "ApexCaptionText") } }, rows } };
        Sections.Children.Add(section);
        Springs.Enter(section, delay: TimeSpan.FromMilliseconds(Motion.StaggerMs * Sections.Children.Count));
    }

    private UIElement GroupOf(IReadOnlyList<Entry> entries)
    {
        var rows = new StackPanel { Spacing = 8 };
        AddRows(rows, entries, entry => RowFor(entry, entry.Subtitle), FirstRows);
        return new StackPanel { Spacing = 8, Children = { Line($"The same password {entries.Count} times", "ApexCaptionText"), rows } };
    }

    // Shows a few and a link to the rest: a first import can bring hundreds, and drawing them all takes a while.
    private static void AddRows<T>(Panel panel, IReadOnlyList<T> items, Func<T, UIElement> create, int count)
    {
        foreach (var item in items.Take(count)) panel.Children.Add(create(item));
        var rest = items.Skip(count).ToList();
        if (rest.Count == 0) return;
        var more = new HyperlinkButton { Content = $"Show more ({rest.Count})", Style = (Style)Application.Current.Resources["ApexLinkButton"] };
        more.Click += (_, _) =>
        {
            var next = panel.Children.Count;
            AddRows(panel, rest, create, MoreRows);
            // Before the link goes, or the focus would jump back to the top.
            panel.UpdateLayout();
            (panel.Children[next] as Control ?? FocusManager.FindFirstFocusableElement(panel.Children[next]) as Control)?.Focus(more.FocusState);
            panel.Children.Remove(more);
        };
        panel.Children.Add(more);
    }

    private Button RowFor(Entry entry, string detail)
    {
        var text = new StackPanel { Children = { Line(entry.Title, "ApexBodyText") } };
        if (detail.Length > 0) text.Children.Add(Line(detail, "ApexCaptionText"));
        var row = new Button
        {
            Content = text,
            Style = (Style)Application.Current.Resources["ApexButton"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left
        };
        AutomationProperties.SetName(row, detail.Length > 0 ? $"{entry.Title}, {detail}" : entry.Title);
        row.Click += (_, _) =>
        {
            Chosen = entry.Id;
            Hide();
        };
        return row;
    }

    private static TextBlock Line(string text, string style) => new() { Text = text, Style = (Style)Application.Current.Resources[style] };
}
