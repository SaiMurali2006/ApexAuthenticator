using System.Numerics;
using Apex.Design;
using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Apex.UI;

// Depleting ring; turns to the danger colour at 5 seconds or less. Animated on the compositor, not by a UI-thread timer.
public sealed partial class CountdownRing : UserControl
{
    private const float Thickness = 3;
    private const double DangerSeconds = 5;

    private readonly ShapeVisual _visual;
    private readonly CompositionSpriteShape _shape;
    private readonly CompositionEllipseGeometry _arc;
    private readonly CompositionColorBrush _stroke;
    private readonly List<(SolidColorBrush Brush, long Token)> _watched = [];

    private TimeSpan _period;
    private double _startProgress;
    private long _startedAt;
    private DispatcherQueueTimer? _next;

    public CountdownRing()
    {
        InitializeComponent();
        var compositor = ElementCompositionPreview.GetElementVisual(Host).Compositor;
        _arc = compositor.CreateEllipseGeometry();
        _stroke = compositor.CreateColorBrush();
        _shape = compositor.CreateSpriteShape(_arc);
        _shape.StrokeBrush = _stroke;
        _shape.StrokeThickness = Thickness;
        _shape.StrokeStartCap = _shape.StrokeEndCap = CompositionStrokeCap.Round;
        _visual = compositor.CreateShapeVisual();
        _visual.Shapes.Add(_shape);
        ElementCompositionPreview.SetElementChildVisual(Host, _visual);

        SizeChanged += (_, e) => Layout(e.NewSize.ToVector2());
        // Foreground and BorderBrush carry the two theme colours; composition brushes can't reference XAML resources.
        RegisterPropertyChangedCallback(ForegroundProperty, (_, _) => Recolor());
        RegisterPropertyChangedCallback(BorderBrushProperty, (_, _) => Recolor());
        // A card that is removed and added back in one go gets Loaded before the stale Unloaded, so each checks where things stand.
        Loaded += (_, _) =>
        {
            if (_next is not null) return;
            _next = DispatcherQueue.CreateTimer();
            _next.IsRepeating = false;
            _next.Tick += OnNext;
            Recolor();
        };
        Unloaded += (_, _) =>
        {
            if (IsLoaded) return;
            Unwatch();
            _arc.StopAnimation("TrimEnd");
            // The native timer holds its handler strongly, which would keep the whole card alive.
            if (_next is null) return;
            _next.Stop();
            _next.Tick -= OnNext;
            _next = null;
        };
    }

    public void Run(TimeSpan period, double remainingFraction)
    {
        if (period <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(period));
        _period = period;
        _startProgress = 1 - Math.Clamp(remainingFraction, 0, 1);
        _startedAt = Environment.TickCount64;
        Animate();
    }

    private double Remaining => 1 - (_startProgress + (Environment.TickCount64 - _startedAt) / _period.TotalMilliseconds) % 1;

    // Runs to the danger mark or the end of the period, then again from there. The compositor's clock is a few percent off
    // the system clock, so an endless loop would drift further from the real countdown every period.
    private void Animate()
    {
        if (_period == default || _next is null) return;
        var remaining = Remaining;
        var seconds = remaining * _period.TotalSeconds;
        var danger = seconds <= DangerSeconds + 0.05;
        var compositor = _visual.Compositor;

        var trim = compositor.CreateScalarKeyFrameAnimation();
        trim.InsertKeyFrame(0, (float)remaining);
        // Without animations the ring still has to tell the time, so it steps once a second instead of sweeping.
        trim.InsertKeyFrame(1, 0, Springs.Enabled
            ? compositor.CreateLinearEasingFunction()
            : compositor.CreateStepEasingFunction(Math.Max(1, (int)Math.Ceiling(seconds))));
        trim.Duration = TimeSpan.FromSeconds(Math.Max(0.02, seconds));
        _arc.StartAnimation("TrimEnd", trim);

        Paint(((SolidColorBrush)(danger ? BorderBrush : Foreground)).Color);
        _next.Interval = TimeSpan.FromSeconds(Math.Max(0.02, danger ? seconds : seconds - DangerSeconds));
        _next.Start();
    }

    private void Paint(Windows.UI.Color color)
    {
        if (!Springs.Enabled)
        {
            _stroke.StopAnimation("Color");
            _stroke.Color = color;
            return;
        }
        var fade = _stroke.Compositor.CreateColorKeyFrameAnimation();
        fade.InsertKeyFrame(1, color);
        fade.Duration = TimeSpan.FromMilliseconds(Motion.RingColorMs);
        _stroke.StartAnimation("Color", fade);
    }

    private void Layout(Vector2 size)
    {
        var centre = size / 2;
        _visual.Size = size;
        _arc.Center = centre;
        _arc.Radius = Vector2.Max(Vector2.Zero, centre - new Vector2(Thickness / 2));
        // The ellipse starts at twelve o'clock and runs clockwise; mirrored, the gap opens clockwise like a clock hand.
        _shape.CenterPoint = centre;
        _shape.Scale = new Vector2(-1, 1);
    }

    private void Recolor()
    {
        if (_next is null) return;
        Unwatch();
        Watch(Foreground);
        Watch(BorderBrush);
        Animate();
    }

    // Accent changes recolour the shared brush in place, which raises nothing on this element.
    private void Watch(Brush brush)
    {
        if (brush is not SolidColorBrush solid) return;
        _watched.Add((solid, solid.RegisterPropertyChangedCallback(SolidColorBrush.ColorProperty, (_, _) => Animate())));
    }

    private void Unwatch()
    {
        foreach (var (brush, token) in _watched) brush.UnregisterPropertyChangedCallback(SolidColorBrush.ColorProperty, token);
        _watched.Clear();
    }

    private void OnNext(DispatcherQueueTimer sender, object args) => Animate();

    private void OnPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (ToolTipService.GetToolTip(this) is not null) return;
        var tip = new ToolTip { Content = "New code" };
        tip.Opened += (_, _) =>
        {
            var left = Math.Max(1, (int)Math.Ceiling(Remaining * _period.TotalSeconds));
            tip.Content = left == 1 ? "New code in 1 second" : $"New code in {left} seconds";
        };
        ToolTipService.SetToolTip(this, tip);
    }
}
