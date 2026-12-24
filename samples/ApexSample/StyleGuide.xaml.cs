using Apex.Design;
using Apex.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexSample;

public sealed partial class StyleGuide : UserControl
{
    private readonly SampleHost _host;
    private readonly Action _close;

    public StyleGuide(SampleHost host, Action close)
    {
        InitializeComponent();
        (_host, _close) = (host, close);
        Mark.Mark = host.Mark;
        Loaded += (_, _) => BackButton.Focus(FocusState.Programmatic);

        var ring = new CountdownRing();
        ring.Run(TimeSpan.FromSeconds(30), 0.7);
        Cards.Children.Add(Card("ItemCard", "With a second row and a ring", new TextBlock { Text = "123 456", Style = Shared("ApexCodeText") }, ring));
        Cards.Children.Add(Card("Compact ItemCard", "With a button of its own", null,
            new Button { Style = Shared("ApexIconButton"), Content = new FontIcon { Glyph = "\uE8C8", Style = Shared("ApexIcon") } }));
    }

    // A click shows what copying looks like, without touching the clipboard.
    private static ItemCard Card(string title, string subtitle, UIElement? detail, UIElement trailing)
    {
        var card = new ItemCard(Guid.NewGuid()) { Detail = detail, Trailing = trailing };
        card.SetText(title, subtitle);
        card.Invoked += _ => card.ShowCopied();
        card.MenuItems = () => [new("Show “Copied”", "\uE8C8", () => card.ShowCopied()), new("Delete", "\uE74D", () => { }, Destructive: true, StartsGroup: true)];
        return card;
    }

    private void OnBack(object sender, RoutedEventArgs e) => _close();
    private void OnInfo(object sender, RoutedEventArgs e) => _host.Toast("ToastKind.Info");
    private void OnSuccess(object sender, RoutedEventArgs e) => _host.Toast("ToastKind.Success", ToastKind.Success);
    private void OnError(object sender, RoutedEventArgs e) => _host.Toast("ToastKind.Error", ToastKind.Error);

    private static Style Shared(string key) => (Style)Application.Current.Resources[key];
}
