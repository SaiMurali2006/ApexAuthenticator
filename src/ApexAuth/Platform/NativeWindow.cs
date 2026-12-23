using Microsoft.UI.Xaml;
using Windows.UI;

namespace ApexAuth.Platform;

public static class NativeWindow
{
    public static nint Handle(Window window) => throw new NotImplementedException();
    // Fixed logical size, no resize/maximise, hidden from Alt+Tab when hidden, capture blocked unless AppEnvironment.AllowScreenCapture.
    public static void Configure(Window window, int logicalWidth, int logicalHeight) => throw new NotImplementedException();
    // Bottom-right of the work area of the monitor that has the cursor, DPI-aware.
    public static void PlaceNearTray(Window window) => throw new NotImplementedException();
    public static void ShowAndFocus(Window window) => throw new NotImplementedException();
    public static void Hide(Window window) => throw new NotImplementedException();
    public static bool IsVisible(Window window) => throw new NotImplementedException();
    public static void SetIcon(Window window, Color accent) => throw new NotImplementedException();
}
