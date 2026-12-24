using System.Diagnostics;
using System.Numerics;
using Apex.Design;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.ViewManagement;

namespace Apex.UI;

// Composition-only animations. Every method is a no-op (end state applied) when Windows animations are off.
public static class Springs
{
    private static readonly UISettings Settings = new();
    private static readonly TimeSpan ExitTime = TimeSpan.FromMilliseconds(Motion.FadeOutMs);

    // Kept on the element itself: projected wrappers can be collected and recreated, the dependency property can't.
    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached("SpringState", typeof(object), typeof(Springs), new PropertyMetadata(null));

    public static bool Enabled => Settings.AnimationsEnabled;

    // Fade + rise + spring to rest. delay staggers lists.
    public static void Enter(UIElement element, double fromY = Motion.RiseBy, double fromScale = 1, TimeSpan delay = default)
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

    public static Task ExitAsync(UIElement element, double toY = Motion.DropBy)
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
        drift.InsertKeyFrame(1, (float)toY, ease);
        drift.Duration = ExitTime;
        visual.StartAnimation("Translation.Y", drift);

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        batch.Completed += (_, _) => done.TrySetResult();
        batch.End();
        // A hidden window may never tick the batch, and navigation must not wait on it.
        return Task.WhenAny(done.Task, Task.Delay(ExitTime * 3));
    }

    // Attach once: squish on press, bouncy release.
    public static void AttachPress(UIElement element, double pressedScale) =>
        AttachPress(element, element, pressedScale);

    // Input on `trigger` moves `target`, for a control whose siblings should move with it.
    public static void AttachPress(UIElement trigger, UIElement target, double pressedScale)
    {
        var state = StateOf(trigger);
        var attached = state.Press is not null;
        state.Press = new(target, (float)pressedScale);
        if (attached) return;

        // Buttons mark pointer and key events handled, so listen to handled ones too.
        trigger.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPressed), true);
        trigger.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnReleased), true);
        trigger.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(OnReleased), true);
        trigger.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(OnReleased), true);
        trigger.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), true);
        trigger.AddHandler(UIElement.KeyUpEvent, new KeyEventHandler(OnKeyUp), true);
        trigger.PointerExited += OnReleased;
        trigger.LostFocus += OnLostFocus;
    }

    public static void Pulse(UIElement element)
    {
        if (!Enabled) return;
        var visual = StateOf(element).Visual;
        var spring = visual.Compositor.CreateSpringVector3Animation();
        spring.InitialVelocity = new Vector3(3, 3, 0);
        spring.FinalValue = Vector3.One;
        (spring.DampingRatio, spring.Period) = Of(Motion.Pulse);
        visual.StartAnimation("Scale", spring);
    }

    public static void Shake(UIElement element)
    {
        if (!Enabled) return;
        var visual = StateOf(element).Visual;
        var spring = visual.Compositor.CreateSpringScalarAnimation();
        spring.InitialVelocity = 700;
        spring.FinalValue = 0;
        (spring.DampingRatio, spring.Period) = Of(Motion.Shake);
        visual.StartAnimation("Translation.X", spring);
    }

    // The element's handoff visual with Translation enabled and scaling about its live centre.
    public static Visual VisualOf(UIElement element) => StateOf(element).Visual;

    public static void SpringScale(Visual visual, Vector3 to, Spring motion, Vector3? from = null, TimeSpan delay = default)
    {
        var spring = visual.Compositor.CreateSpringVector3Animation();
        if (from is { } start)
        {
            spring.InitialValue = start;
            spring.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        }
        spring.FinalValue = to;
        (spring.DampingRatio, spring.Period) = Of(motion);
        spring.DelayTime = delay;
        visual.StartAnimation("Scale", spring);
    }

    public static void SpringY(Visual visual, double to, Spring motion, double? from = null, TimeSpan delay = default)
    {
        var spring = visual.Compositor.CreateSpringScalarAnimation();
        if (from is { } start)
        {
            spring.InitialValue = (float)start;
            spring.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        }
        spring.FinalValue = (float)to;
        (spring.DampingRatio, spring.Period) = Of(motion);
        spring.DelayTime = delay;
        visual.StartAnimation("Translation.Y", spring);
    }

    // One turn clockwise, ending where it began.
    public static void Turn(UIElement element, Spring motion)
    {
        if (!Enabled) return;
        var visual = StateOf(element).Visual;
        var spring = visual.Compositor.CreateSpringScalarAnimation();
        spring.InitialValue = -360;
        spring.FinalValue = 0;
        (spring.DampingRatio, spring.Period) = Of(motion);
        visual.StartAnimation("RotationAngleInDegrees", spring);
    }

    public static void Fade(Visual visual, double to, double milliseconds, double? from = null, TimeSpan delay = default)
    {
        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        if (from is { } start)
        {
            fade.InsertKeyFrame(0, (float)start);
            fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        }
        fade.InsertKeyFrame(1, (float)to, visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.7f), new Vector2(0.3f, 1)));
        fade.Duration = TimeSpan.FromMilliseconds(milliseconds);
        fade.DelayTime = delay;
        visual.StartAnimation("Opacity", fade);
    }

    private static (float Damping, TimeSpan Period) Of(Spring motion) => ((float)motion.Damping, TimeSpan.FromMilliseconds(motion.PeriodMs));

    private static void Play(Visual visual, double fromY, double fromScale, TimeSpan delay)
    {
        Fade(visual, 1, Motion.FadeInMs, 0, delay);
        SpringY(visual, 0, Motion.Rise, fromY, delay);
        if (fromScale != 1) SpringScale(visual, Vector3.One, Motion.Grow, new Vector3((float)fromScale, (float)fromScale, 1), delay);
    }

    public static void Rest(Visual visual)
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

        // WinUI stops sending pointer input to everything inside an element that has both UIElement.Translation and a handoff visual.
        Debug.Assert(element.Translation == Vector3.Zero, "Animate a parent or child of this element instead: it would stop reacting to the mouse.");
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

    private static void Press(UIElement trigger)
    {
        if (StateOf(trigger).Press is not { Down: false } press || !Enabled) return;
        press.Down = true;
        SpringScale(VisualOf(press.Target), new Vector3(press.Scale, press.Scale, 1), Motion.Press);
    }

    private static void Release(UIElement trigger)
    {
        if (StateOf(trigger).Press is not { Down: true } press) return;
        press.Down = false;
        var visual = VisualOf(press.Target);
        if (Enabled) SpringScale(visual, Vector3.One, Motion.Release);
        else visual.Scale = Vector3.One;
    }

    private sealed class ElementState(Visual visual)
    {
        public Visual Visual { get; } = visual;
        public PendingEnter? PendingEnter { get; set; }
        public PressState? Press { get; set; }
    }

    private sealed record PendingEnter(double FromY, double FromScale, TimeSpan Delay);

    private sealed class PressState(UIElement target, float scale)
    {
        public UIElement Target { get; } = target;
        public float Scale { get; } = scale;
        public bool Down { get; set; }
    }
}
