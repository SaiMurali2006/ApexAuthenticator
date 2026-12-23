using Apex.App;
using Apex.Platform;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Apex.Shell;

// Fires Elapsed after AutoLockMinutes without pointer or key input in the window, hidden or visible.
public sealed class AutoLock(AppSettings settings)
{
    // Kept on the element itself: projected wrappers can be collected and recreated, the dependency property can't.
    private static readonly DependencyProperty WatchedProperty =
        DependencyProperty.RegisterAttached("Watched", typeof(bool), typeof(AutoLock), new PropertyMetadata(false));

    private readonly IdleDeadline _deadline = new(settings, () => SystemClock.Uptime);
    private DispatcherQueueTimer? _timer;
    private Point _pointer;

    public event Action? Elapsed;

    public void Attach(UIElement root)
    {
        _timer = root.DispatcherQueue.CreateTimer();
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => Check();
        Watch(root);
        // Dialogs and flyouts live outside root. They take focus when they open, which leads to their own top element.
        FocusManager.GotFocus += (_, e) => { if (e.NewFocusedElement is { } focused) Watch(TopOf(focused)); };
    }

    public void Start()
    {
        _deadline.Restart();
        Schedule();
    }

    public void Stop() => _timer?.Stop();

    private void Schedule()
    {
        if (_timer is null) throw new InvalidOperationException("Call Attach first.");
        _timer.Interval = _deadline.NextCheck;
        _timer.Start();
    }

    private void Check()
    {
        if (!_deadline.HasPassed) { Schedule(); return; }
        Stop();
        Elapsed?.Invoke();
    }

    private void OnInput()
    {
        if (_timer is { IsRunning: true } && !_deadline.TryExtend()) Check();
    }

    private void Watch(UIElement element)
    {
        if ((bool)element.GetValue(WatchedProperty)) return;
        element.SetValue(WatchedProperty, true);
        element.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnPointerMoved), handledEventsToo: true);
        element.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => OnInput()), handledEventsToo: true);
        element.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, _) => OnInput()), handledEventsToo: true);
        element.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, _) => OnInput()), handledEventsToo: true);
    }

    // XAML repeats the last move when content changes under a resting pointer, which is not input.
    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var position = e.GetCurrentPoint(null).Position;
        if (position == _pointer) return;
        _pointer = position;
        OnInput();
    }

    private static UIElement TopOf(DependencyObject element)
    {
        var top = element as UIElement;
        while (VisualTreeHelper.GetParent(element) is { } parent)
        {
            element = parent;
            top = parent as UIElement ?? top;
        }
        return top!;
    }
}
