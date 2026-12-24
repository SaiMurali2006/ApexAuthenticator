using Apex.Design;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Apex.UI;

// Lay it over the whole window: it draws one pill at the bottom centre and never takes input.
public sealed partial class ToastHost : UserControl
{
    private const double SecondsPerCharacter = 0.06;
    private readonly DispatcherQueueTimer _timer;
    private FrameworkElement? _current;

    public ToastHost()
    {
        InitializeComponent();
        _timer = DispatcherQueue.CreateTimer();
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => Dismiss();
    }

    public void Show(string message, ToastKind kind)
    {
        Dismiss();

        var (glyph, brush) = kind switch
        {
            ToastKind.Success => ("\uEC61", "ApexSuccessBrush"),
            ToastKind.Error => ("\uEB90", "ApexDangerBrush"),
            _ => ("\uF167", "ApexAccentTextBrush"),
        };
        var pill = (Grid)((DataTemplate)Resources["Pill"]).LoadContent();
        var row = (StackPanel)((Border)pill.Children[0]).Child;
        var icon = (FontIcon)row.Children[0];
        var text = (TextBlock)row.Children[1];
        icon.Glyph = glyph;
        icon.Foreground = Tokens.Brush(brush, ActualTheme);
        text.Text = message;

        _current = pill;
        Host.Children.Add(pill);
        Springs.Enter(pill, Motion.ToastRiseBy, Motion.ToastGrowFrom);
        Announce(text, message, kind);

        _timer.Interval = TimeSpan.FromSeconds(Math.Max(kind == ToastKind.Error ? 4 : 1.8, message.Length * SecondsPerCharacter));
        _timer.Start();
    }

    private async void Dismiss()
    {
        _timer.Stop();
        if (_current is not { } leaving) return;
        _current = null;
        await Springs.ExitAsync(leaving, Motion.ToastDropBy);
        Host.Children.Remove(leaving);
    }

    private static void Announce(TextBlock text, string message, ToastKind kind)
    {
        var error = kind == ToastKind.Error;
        FrameworkElementAutomationPeer.CreatePeerForElement(text).RaiseNotificationEvent(
            error ? AutomationNotificationKind.ActionAborted : AutomationNotificationKind.ActionCompleted,
            error ? AutomationNotificationProcessing.ImportantAll : AutomationNotificationProcessing.MostRecent,
            message, "ApexToast");
    }
}
