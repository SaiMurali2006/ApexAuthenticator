using System.Runtime.CompilerServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using Windows.Graphics;

namespace Apex.Platform;

public static unsafe class NativeWindow
{
    private const int EdgeMargin = 12;
    private const float BaseDpi = 96;
    private const uint ExcludeFromCapture = 0x11, BlackInCapture = 0x1;
    private const uint VisibleBounds = 9, CornerPreference = 33;
    private const int RoundCorners = 2;
    private const nuint SmallIcon = 0, LargeIcon = 1;
    private const int LargeIconWidth = 11, SmallIconWidth = 49;

    private sealed class State
    {
        public int Width, Height;
        public nint Small, Large;
    }

    private static readonly ConditionalWeakTable<Window, State> States = [];

    public static nint Handle(Window window) => WindowNative.GetWindowHandle(window);

    // Fixed logical size, no resize/maximise, hidden from Alt+Tab when hidden, screen capture blocked unless allowed.
    public static void Configure(Window window, int logicalWidth, int logicalHeight, bool allowCapture = false)
    {
        var state = States.GetOrCreateValue(window);
        (state.Width, state.Height) = (logicalWidth, logicalHeight);

        var presenter = OverlappedPresenter.Create();
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        window.AppWindow.SetPresenter(presenter);

        var hwnd = Handle(window);
        // Fails on Windows 10, which has square corners.
        var corners = RoundCorners;
        Native.DwmSetWindowAttribute(hwnd, CornerPreference, &corners, sizeof(int));
        if (!allowCapture && Native.SetWindowDisplayAffinity(hwnd, ExcludeFromCapture) == 0)
            Native.SetWindowDisplayAffinity(hwnd, BlackInCapture);

        var scale = Native.GetDpiForWindow(hwnd) / BaseDpi;
        var position = window.AppWindow.Position;
        SetVisibleBounds(window, new RectInt32(position.X, position.Y, Scale(logicalWidth, scale), Scale(logicalHeight, scale)));
    }

    // Bottom-right of the work area of the monitor that has the cursor, DPI-aware.
    public static void PlaceNearTray(Window window)
    {
        if (!States.TryGetValue(window, out var state)) throw new InvalidOperationException("Call Configure first.");
        NativePoint cursor;
        if (Native.GetCursorPos(&cursor) == 0) cursor = default;
        var area = DisplayArea.GetFromPoint(new PointInt32(cursor.X, cursor.Y), DisplayAreaFallback.Primary);
        uint dpi, unused;
        if (Native.GetDpiForMonitor(Win32Interop.GetMonitorFromDisplayId(area.DisplayId), 0, &dpi, &unused) != 0)
            dpi = Native.GetDpiForSystem();

        var scale = dpi / BaseDpi;
        var margin = Scale(EdgeMargin, scale);
        var work = area.WorkArea;
        // Small screens at high scaling can be shorter than the window.
        var width = Math.Min(Scale(state.Width, scale), work.Width - 2 * margin);
        var height = Math.Min(Scale(state.Height, scale), work.Height - 2 * margin);
        var target = new RectInt32(work.X + work.Width - margin - width, work.Y + work.Height - margin - height, width, height);

        RestoreIfMinimised(window);
        // Entering a monitor with another scale makes Windows resize the window, so that has to happen first.
        if (Native.GetDpiForWindow(Handle(window)) != dpi) window.AppWindow.MoveAndResize(target);
        SetVisibleBounds(window, target);
    }

    public static void ShowAndFocus(Window window)
    {
        RestoreIfMinimised(window);
        window.AppWindow.Show();
        window.Activate();
        Native.SetForegroundWindow(Handle(window));
    }

    public static void Hide(Window window) => window.AppWindow.Hide();

    // False while minimised as well: the user cannot see it.
    public static bool IsVisible(Window window)
    {
        var hwnd = Handle(window);
        return Native.IsWindowVisible(hwnd) != 0 && Native.IsIconic(hwnd) == 0;
    }

    // `drawIcon` returns straight-alpha BGRA pixels for a square of the given size.
    public static void SetIcon(Window window, Func<int, byte[]> drawIcon)
    {
        var state = States.GetOrCreateValue(window);
        var hwnd = Handle(window);
        var dpi = Native.GetDpiForWindow(hwnd);
        state.Small = Replace(SmallIcon, SmallIconWidth, state.Small);
        state.Large = Replace(LargeIcon, LargeIconWidth, state.Large);

        nint Replace(nuint kind, int metric, nint previous)
        {
            var icon = IconImage.Create(Native.GetSystemMetricsForDpi(metric, dpi), drawIcon);
            Native.SendMessageW(hwnd, Native.WM_SETICON, kind, icon);
            if (previous != 0) Native.DestroyIcon(previous);
            return icon;
        }
    }

    // A window's rectangle includes an invisible margin on some sides, which would shrink the window and widen the gap to the screen edge.
    private static void SetVisibleBounds(Window window, RectInt32 target)
    {
        var app = window.AppWindow;
        NativeRect visible;
        if (Native.DwmGetWindowAttribute(Handle(window), VisibleBounds, &visible, (uint)sizeof(NativeRect)) == 0)
        {
            int left = visible.Left - app.Position.X, top = visible.Top - app.Position.Y;
            int right = app.Position.X + app.Size.Width - visible.Right, bottom = app.Position.Y + app.Size.Height - visible.Bottom;
            target = new RectInt32(target.X - left, target.Y - top, target.Width + left + right, target.Height + top + bottom);
        }
        app.MoveAndResize(target);
    }

    private static void RestoreIfMinimised(Window window)
    {
        if (window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter) presenter.Restore();
    }

    private static int Scale(int logical, float scale) => (int)MathF.Round(logical * scale);
}
