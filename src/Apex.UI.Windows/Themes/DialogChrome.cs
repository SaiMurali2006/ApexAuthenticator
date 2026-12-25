using Apex.Design;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Apex.UI;

// The parts of the ApexDialog style that WinUI's dialog template gives no setter for.
public static class DialogChrome
{
    public static readonly DependencyProperty AttachedProperty =
        DependencyProperty.RegisterAttached("Attached", typeof(bool), typeof(DialogChrome), new PropertyMetadata(false, OnAttachedChanged));

    public static bool GetAttached(DependencyObject element) => (bool)element.GetValue(AttachedProperty);
    public static void SetAttached(DependencyObject element, bool value) => element.SetValue(AttachedProperty, value);

    private static void OnAttachedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var dialog = (ContentDialog)d;
        dialog.Loading -= OnLoading;
        dialog.Loaded -= OnLoaded;
        if (!(bool)e.NewValue) return;
        dialog.Loading += OnLoading;
        dialog.Loaded += OnLoaded;
    }

    // A dialog sits outside the content tree, so by itself it follows the app's theme instead of the window's.
    // Setting the theme also makes the stock template pick up the overrides in Tokens.xaml.
    private static void OnLoading(FrameworkElement sender, object args)
    {
        if (sender.XamlRoot?.Content is FrameworkElement root) sender.RequestedTheme = root.ActualTheme;
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        var dialog = (ContentDialog)sender;
        if (Find(dialog, "Container") is not Border container || Find(container, "BackgroundElement") is not Border card) return;
        // Not the card: WinUI sets its Translation for the shadow, see Springs.StateOf. The stock opening also scales it down from 1.05.
        Springs.Enter(container, Motion.DialogRiseBy, Motion.DialogGrowFrom);

        // Content and buttons share one padding resource, which would double the gap between them.
        if (Find(card, "CommandSpace") is Grid commands) commands.Padding = commands.Padding with { Top = 0 };
        Prepare("PrimaryButton", ContentDialogButton.Primary);
        Prepare("SecondaryButton", ContentDialogButton.Secondary);
        Prepare("CloseButton", ContentDialogButton.Close);

        // The template restyles the default button with WinUI's own accent style, so these can't come from ours.
        void Prepare(string name, ContentDialogButton kind)
        {
            if (Find(card, name) is not Button button) return;
            button.MinHeight = 36;
            if (dialog.DefaultButton == kind) button.FontWeight = FontWeights.SemiBold;
            Springs.AttachPress(button, Motion.PressedButton);
        }
    }

    private static DependencyObject? Find(DependencyObject parent, string name)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is FrameworkElement element && element.Name == name) return child;
            if (Find(child, name) is { } match) return match;
        }
        return null;
    }
}
