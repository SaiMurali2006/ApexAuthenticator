using System.Diagnostics;
using ApexAuth.Motion;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace ApexAuth.Controls;

// WinUI's Expander takes its new height at once and slides the content in afterwards, so everything around it jumps.
// This one grows and shrinks on a spring and takes the layout along. Opens downwards only.
public sealed class SpringExpander : Expander
{
    private const double OpenDamping = 0.72, OpenPeriodMs = 42;
    private const double CloseDamping = 0.99, ClosePeriodMs = 28;
    private const double SettledPeriods = 8;

    private FrameworkElement? _clip;
    private FrameworkElement? _content;
    private long _started;
    private double _from;
    private double _to;
    private bool _moving;

    public SpringExpander()
    {
        Expanding += (_, _) => Move(true);
        Collapsed += (_, _) => Move(false);
        Unloaded += (_, _) => Finish();
    }

    protected override void OnApplyTemplate()
    {
        _clip = (FrameworkElement)GetTemplateChild("ExpanderContentClip");
        _content = (FrameworkElement)GetTemplateChild("ExpanderContent");
        // The stock states only slide the content and set its visibility, which happens here instead.
        // Removed before the base class enters the first one, because a storyboard keeps holding its values.
        foreach (var group in VisualStateManager.GetVisualStateGroups((FrameworkElement)VisualTreeHelper.GetChild(this, 0)))
            if (group.Name == "ExpandStates")
                foreach (var state in group.States) state.Storyboard = null;
        base.OnApplyTemplate();
        Finish();
    }

    private void Move(bool open)
    {
        if (_clip is null || _content is null) return;
        _content.Visibility = Visibility.Visible;
        if (!Springs.Enabled || !IsLoaded) { Finish(); return; }

        _from = _clip.ActualHeight;
        _to = 0;
        if (open)
        {
            _content.Measure(new Size(_clip.ActualWidth, double.PositiveInfinity));
            _to = _content.DesiredSize.Height;
        }
        _clip.Height = _from;
        _started = Stopwatch.GetTimestamp();
        if (!_moving) CompositionTarget.Rendering += OnRendering;
        _moving = true;
    }

    private void OnRendering(object? sender, object e)
    {
        var (damping, period) = IsExpanded ? (OpenDamping, OpenPeriodMs) : (CloseDamping, ClosePeriodMs);
        var time = Stopwatch.GetElapsedTime(_started).TotalMilliseconds / period;
        if (time >= SettledPeriods) { Finish(); return; }

        var frequency = Math.Sqrt(1 - damping * damping);
        var left = Math.Exp(-damping * time) * (Math.Cos(frequency * time) + damping / frequency * Math.Sin(frequency * time));
        _clip!.Height = Math.Max(0, _to + (_from - _to) * left);
        if (IsExpanded) KeepInView();
    }

    private void Finish()
    {
        if (_moving) CompositionTarget.Rendering -= OnRendering;
        _moving = false;
        if (_clip is null || _content is null) return;
        _clip.Height = double.NaN;
        _content.Visibility = IsExpanded ? Visibility.Visible : Visibility.Collapsed;
        if (IsExpanded && IsLoaded) KeepInView();
    }

    private void KeepInView()
    {
        _clip!.UpdateLayout();
        _clip.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
    }
}
