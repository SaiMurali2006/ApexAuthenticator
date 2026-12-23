using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.ViewManagement;

namespace ApexAuth.Motion;

// Composition-only animations. Every method is a no-op (end state applied) when Windows animations are off.
public static class Springs
{
    private static readonly UISettings Settings = new();
    private static readonly TimeSpan ExitTime = TimeSpan.FromMilliseconds(130);

    // Kept on the element itself: projected wrappers can be collected and recreated, the dependency property can't.
    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached("SpringState", typeof(object), typeof(Springs), new PropertyMetadata(null));

    public static bool Enabled => Settings.AnimationsEnabled;

    // Fade + rise + spring to rest. delay staggers lists.
    public static void Enter(UIElement element, float fromY = 14, float fromScale = 1f, TimeSpan delay = default)
    {
        var state = StateOf(element);
        if (!Enabled)
        {
            state.PendingEnter = null;
            Rest(state.Visual);
            return;
        }

        // Animations start ticking when they are committed, so one started off-tree would be over before it is seen.
        if (element is FrameworkElement { IsLoaded: false } pending)
        {
            state.Visual.StopAnimation("Opacity");
            state.Visual.Opacity = 0;
            if (state.PendingEnter is null) pending.Loaded += OnLoaded;
            state.PendingEnter = new(fromY, fromScale, delay);
            return;
        }

        Play(state.Visual, fromY, fromScale, delay);
    }

    public static Task ExitAsync(UIElement element, float toY = 8)
    {
        var state = StateOf(element);
        var visual = state.Visual;
        state.PendingEnter = null;
        if (!Enabled || element is FrameworkElement { IsLoaded: false })
        {
            visual.StopAnimation("Opacity");
            visual.Opacity = 0;
            return Task.CompletedTask;
        }

        var compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.4f, 0), new Vector2(1, 0.7f));
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1, 0, ease);
        fade.Duration = ExitTime;
        visual.StartAnimation("Opacity", fade);

        var drift = compositor.CreateScalarKeyFrameAnimation();
        drift.InsertKeyFrame(1, toY, ease);
        drift.Duration = ExitTime;
        visual.StartAnimation("Translation.Y", drift);

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        batch.Completed += (_, _) => done.TrySetResult();
        batch.End();
        // A hidden window may never tick the batch, and navigation must not wait on it.
        return Task.WhenAny(done.Task, Task.Delay(ExitTime * 3));
    }

    // Attach once: squish on press, bouncy release; optional hover lift.
    public static void AttachPress(UIElement element, float pressedScale = 0.94f, float hoverLift = 0f) =>
        AttachPress(element, element, pressedScale, hoverLift);

    // Input on `trigger` moves `target`, for a control whose siblings should move with it.
    internal static void AttachPress(UIElement trigger, UIElement target, float pressedScale, float hoverLift = 0f)
    {
        var state = StateOf(trigger);
        var attached = state.Press is not null;
        state.Press = new(target, pressedScale, hoverLift);
        if (attached) return;

        // Buttons mark pointer and key events handled, so listen to handled ones too.
        trigger.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPressed), true);
        trigger.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnReleased), true);
        trigger.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(OnReleased), true);
        trigger.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(OnReleased), true);
        trigger.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), true);
        trigger.AddHandler(UIElement.KeyUpEvent, new KeyEventHandler(OnKeyUp), true);
        trigger.PointerEntered += OnEntered;
        trigger.PointerExited += OnExited;
        trigger.LostFocus += OnLostFocus;
    }

    public static void Pulse(UIElement element)
    {
        if (!Enabled) return;
        var visual = StateOf(element).Visual;
        var spring = visual.Compositor.CreateSpringVector3Animation();
        spring.InitialVelocity = new Vector3(3, 3, 0);
        spring.FinalValue = Vector3.One;
        spring.DampingRatio = 0.42f;
        spring.Period = TimeSpan.FromMilliseconds(45);
        visual.StartAnimation("Scale", spring);
    }

    public static void Shake(UIElement element)
    {
        if (!Enabled) return;
        var visual = StateOf(element).Visual;
        var spring = visual.Compositor.CreateSpringScalarAnimation();
        spring.InitialVelocity = 700;
        spring.FinalValue = 0;
        spring.DampingRatio = 0.17f;
        spring.Period = TimeSpan.FromMilliseconds(15);
        visual.StartAnimation("Translation.X", spring);
    }

    // The element's handoff visual with Translation enabled and scaling about its live centre.
    internal static Visual VisualOf(UIElement element) => StateOf(element).Visual;

    // Period is the inverse of the angular frequency: one bounce takes about 6.3 periods, settling about 4 periods / damping.
    internal static void SpringScale(Visual visual, Vector3 to, float damping, double periodMs, Vector3? from = null, TimeSpan delay = default)
    {
        var spring = visual.Compositor.CreateSpringVector3Animation();
        if (from is { } start)
        {
            spring.InitialValue = start;
            spring.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        }
        spring.FinalValue = to;
        spring.DampingRatio = damping;
        spring.Period = TimeSpan.FromMilliseconds(periodMs);
        spring.DelayTime = delay;
        visual.StartAnimation("Scale", spring);
    }

    internal static void SpringY(Visual visual, float to, float damping, double periodMs, float? from = null, TimeSpan delay = default)
    {
        var spring = visual.Compositor.CreateSpringScalarAnimation();
        if (from is { } start)
        {
            spring.InitialValue = start;
            spring.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        }
        spring.FinalValue = to;
        spring.DampingRatio = damping;
        spring.Period = TimeSpan.FromMilliseconds(periodMs);
        spring.DelayTime = delay;
        visual.StartAnimation("Translation.Y", spring);
    }

    internal static void Fade(Visual visual, float to, double milliseconds, float? from = null, TimeSpan delay = default)
    {
        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        if (from is { } start)
        {
            fade.InsertKeyFrame(0, start);
            fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        }
        fade.InsertKeyFrame(1, to, visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.7f), new Vector2(0.3f, 1)));
        fade.Duration = TimeSpan.FromMilliseconds(milliseconds);
        fade.DelayTime = delay;
        visual.StartAnimation("Opacity", fade);
    }

    private static void Play(Visual visual, float fromY, float fromScale, TimeSpan delay)
    {
        Fade(visual, 1, 160, 0, delay);
        SpringY(visual, 0, 0.62f, 60, fromY, delay);
        if (fromScale != 1f) SpringScale(visual, Vector3.One, 0.55f, 55, new Vector3(fromScale, fromScale, 1), delay);
    }

    internal static void Rest(Visual visual)
    {
        visual.StopAnimation("Opacity");
        visual.StopAnimation("Scale");
        visual.StopAnimation("Translation.X");
        visual.StopAnimation("Translation.Y");
        visual.Opacity = 1;
        visual.Scale = Vector3.One;
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
    }

    private static ElementState StateOf(UIElement element)
    {
        if (element.GetValue(StateProperty) is ElementState existing) return existing;

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
        // Tracks layout on the compositor, so a resize mid-spring stays centred without a SizeChanged handler.
        visual.StartAnimation("CenterPoint", visual.Compositor.CreateExpressionAnimation(
            "Vector3(this.Target.Size.X * 0.5, this.Target.Size.Y * 0.5, 0)"));

        var state = new ElementState(visual);
        element.SetValue(StateProperty, state);
        return state;
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        element.Loaded -= OnLoaded;
        var state = StateOf(element);
        if (state.PendingEnter is not { } enter) return;
        state.PendingEnter = null;
        Play(state.Visual, enter.FromY, enter.FromScale, enter.Delay);
    }

    private static void OnPressed(object sender, PointerRoutedEventArgs e) => Press((UIElement)sender);
    private static void OnReleased(object sender, PointerRoutedEventArgs e) => Release((UIElement)sender);
    private static void OnLostFocus(object sender, RoutedEventArgs e) => Release((UIElement)sender);

    private static void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Space or VirtualKey.Enter && !e.KeyStatus.WasKeyDown) Press((UIElement)sender);
    }

    private static void OnKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Space or VirtualKey.Enter) Release((UIElement)sender);
    }

    private static void OnEntered(object sender, PointerRoutedEventArgs e) => Lift((UIElement)sender, true);

    private static void OnExited(object sender, PointerRoutedEventArgs e)
    {
        Release((UIElement)sender);
        Lift((UIElement)sender, false);
    }

    private static void Press(UIElement trigger)
    {
        if (StateOf(trigger).Press is not { Down: false } press || !Enabled) return;
        press.Down = true;
        SpringScale(VisualOf(press.Target), new Vector3(press.Scale, press.Scale, 1), 0.9f, 16);
    }

    private static void Release(UIElement trigger)
    {
        if (StateOf(trigger).Press is not { Down: true } press) return;
        press.Down = false;
        var visual = VisualOf(press.Target);
        if (Enabled) SpringScale(visual, Vector3.One, 0.42f, 45);
        else visual.Scale = Vector3.One;
    }

    private static void Lift(UIElement trigger, bool raised)
    {
        if (StateOf(trigger).Press is not { Lift: not 0 } press || !Enabled) return;
        SpringY(VisualOf(press.Target), raised ? -press.Lift : 0, 0.6f, 50);
    }

    private sealed class ElementState(Visual visual)
    {
        public Visual Visual { get; } = visual;
        public PendingEnter? PendingEnter { get; set; }
        public PressState? Press { get; set; }
    }

    private sealed record PendingEnter(float FromY, float FromScale, TimeSpan Delay);

    private sealed class PressState(UIElement target, float scale, float lift)
    {
        public UIElement Target { get; } = target;
        public float Scale { get; } = scale;
        public float Lift { get; } = lift;
        public bool Down { get; set; }
    }
}
