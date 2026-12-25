using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Views;

public sealed partial class GeneratorDialog : ContentDialog
{
    private static readonly TimeSpan ResultTime = TimeSpan.FromMilliseconds(1100);

    private readonly AppHost _host;
    private int _stamp;

    public GeneratorDialog(AppHost host)
    {
        InitializeComponent();
        _host = host;
    }

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args) => Generator.Clear();

    private async void OnCopy(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        var copied = _host.TryCopy(Generator.Result);
        PrimaryButtonText = copied ? "Copied" : "Not copied";
        // The dialog itself can't announce anything.
        if (copied && GetTemplateChild("PrimaryButton") is Button button)
            FrameworkElementAutomationPeer.CreatePeerForElement(button).RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, "Copied", "ApexCopied");

        var stamp = ++_stamp;
        await Task.Delay(ResultTime);
        if (stamp == _stamp) PrimaryButtonText = "Copy";
    }
}
