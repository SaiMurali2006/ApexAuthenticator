using System.Numerics;
using Apex.Design;
using Apex.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Controls;

// Copies one value and shows for a moment whether it worked.
public sealed class CopyButton : Button
{
    private const string CopyGlyph = "\uE8C8", DoneGlyph = "\uEC61", FailedGlyph = "\uEB90";
    private static readonly TimeSpan ResultTime = TimeSpan.FromMilliseconds(1100);
    private static readonly Spring Pop = new(0.4, 45);

    private readonly FontIcon _icon = new() { FontSize = 16, Glyph = CopyGlyph };
    private int _stamp;

    // `copy` returns false when it didn't work, after telling the user why.
    public CopyButton(string subject, Func<bool> copy)
    {
        Style = (Style)Application.Current.Resources["ApexIconButton"];
        Content = _icon;
        AutomationProperties.SetName(this, $"Copy {subject}");
        ToolTipService.SetToolTip(this, $"Copy {subject}");
        Click += (_, _) => ShowResult(copy());
    }

    private async void ShowResult(bool copied)
    {
        _icon.Glyph = copied ? DoneGlyph : FailedGlyph;
        _icon.Foreground = Tokens.Brush(copied ? "ApexSuccessBrush" : "ApexDangerBrush", ActualTheme);
        if (Springs.Enabled) Springs.SpringScale(Springs.VisualOf(_icon), Vector3.One, Pop, new Vector3(0.3f, 0.3f, 1));
        if (copied)
            FrameworkElementAutomationPeer.CreatePeerForElement(this).RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, "Copied", "ApexCopied");

        var stamp = ++_stamp;
        await Task.Delay(ResultTime);
        if (stamp != _stamp) return;
        _icon.Glyph = CopyGlyph;
        _icon.ClearValue(IconElement.ForegroundProperty);
    }
}
