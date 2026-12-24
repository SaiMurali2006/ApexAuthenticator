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

    private async void OnCopy(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        var copied = _host.TryCopy(Generator.Result);
        PrimaryButtonText = copied ? "Copied" : "Not copied";
        if (copied)
            FrameworkElementAutomationPeer.CreatePeerForElement(this)?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, "Copied", "ApexCopied");

        var stamp = ++_stamp;
        await Task.Delay(ResultTime);
        if (stamp == _stamp) PrimaryButtonText = "Copy";
    }
}
