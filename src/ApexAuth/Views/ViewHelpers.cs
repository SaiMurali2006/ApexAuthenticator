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
        if (string.IsNullOrEmpty(message)) return;
        FrameworkElementAutomationPeer.CreatePeerForElement(block)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        // A long dialog scrolls, and the message may be outside the part that shows. Queued so that layout has placed it.
        block.DispatcherQueue.TryEnqueue(() => block.StartBringIntoView());
    }

    public static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}
