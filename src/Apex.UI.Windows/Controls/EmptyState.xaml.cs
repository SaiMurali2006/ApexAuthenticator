using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Apex.UI;

// What a list shows before there is anything in it: an icon, what to do, up to two buttons to do it, and a hint. Leave out what isn't needed.
public sealed partial class EmptyState : UserControl
{
    public EmptyState() => InitializeComponent();

    public event RoutedEventHandler? PrimaryClick;
    public event RoutedEventHandler? SecondaryClick;

    public string Glyph { get => Icon.Glyph; set => Icon.Glyph = value; }
    public string Title { get => TitleText.Text; set => TitleText.Text = value; }
    public string Text { get => BodyText.Text; set => BodyText.Text = value; }
    public string PrimaryText { get => (string)PrimaryButton.Content; set => Label(PrimaryButton, value); }
    public string SecondaryText { get => (string)SecondaryButton.Content; set => Label(SecondaryButton, value); }

    public string Hint
    {
        get => HintText.Text;
        set
        {
            HintText.Text = value;
            HintText.Visibility = ViewHelpers.Visible(value.Length > 0);
        }
    }

    private static void Label(Button button, string text)
    {
        button.Content = text;
        button.Visibility = ViewHelpers.Visible(text.Length > 0);
    }

    private void OnPrimaryClick(object sender, RoutedEventArgs e) => PrimaryClick?.Invoke(this, e);
    private void OnSecondaryClick(object sender, RoutedEventArgs e) => SecondaryClick?.Invoke(this, e);
}
