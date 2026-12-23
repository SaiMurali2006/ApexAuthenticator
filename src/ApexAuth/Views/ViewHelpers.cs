using Microsoft.UI.Dispatching;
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
        // A long dialog scrolls, and the message may be outside the part that shows. Low priority, so it runs after a focus change has scrolled.
        block.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            block.UpdateLayout();
            block.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        });
    }

    // For a box that holds words of the recovery phrase: nothing typed there reaches the clipboard, the spelling checker or word suggestions.
    public static void KeepPrivate(this TextBox box)
    {
        box.IsSpellCheckEnabled = box.IsTextPredictionEnabled = false;
        box.CopyingToClipboard += (_, args) => args.Handled = true;
        box.CuttingToClipboard += (_, args) => args.Handled = true;
    }

    public static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}
