using ApexAuth.Platform;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace ApexAuth.Services;

// Fires Elapsed after AutoLockMinutes without pointer or key input in the window, hidden or visible.
public sealed class AutoLock(SettingsService settings)
{
    // Upper bound on how late a changed setting or a resume from sleep is noticed.
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(10);

    // Kept on the element itself: projected wrappers can be collected and recreated, the dependency property can't.
    private static readonly DependencyProperty WatchedProperty =
        DependencyProperty.RegisterAttached("Watched", typeof(bool), typeof(AutoLock), new PropertyMetadata(false));

    private DispatcherQueueTimer? _timer;
    private Point _pointer;
    private ulong _lastInput;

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
        _lastInput = Native.GetTickCount64();
        Schedule();
    }

    public void Stop() => _timer?.Stop();

    // GetTickCount64 keeps counting through sleep and ignores changes to the clock.
    private TimeSpan Remaining => TimeSpan.FromMinutes(settings.AutoLockMinutes) - TimeSpan.FromMilliseconds(Native.GetTickCount64() - _lastInput);

    private void Schedule()
    {
        if (_timer is null) throw new InvalidOperationException("Call Attach first.");
        var remaining = Remaining;
        _timer.Interval = remaining < CheckEvery ? remaining : CheckEvery;
        _timer.Start();
    }

    private void Check()
    {
        if (Remaining > TimeSpan.Zero) { Schedule(); return; }
        Stop();
        Elapsed?.Invoke();
    }

    private void OnInput()
    {
        if (_timer is not { IsRunning: true }) return;
        // Input that arrives after the deadline, such as the first touch after a resume, locks instead of extending.
        if (Remaining > TimeSpan.Zero) _lastInput = Native.GetTickCount64();
        else Check();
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
