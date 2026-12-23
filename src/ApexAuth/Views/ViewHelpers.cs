using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth.Views;

internal static class ViewHelpers
{
    // Shows or hides an inline message and has screen readers announce it.
    public static void SetMessage(this TextBlock block, string? message)
    {
        block.Text = message ?? "";
        block.Visibility = Visible(!string.IsNullOrEmpty(message));
        if (!string.IsNullOrEmpty(message))
            FrameworkElementAutomationPeer.CreatePeerForElement(block)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    public static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}
