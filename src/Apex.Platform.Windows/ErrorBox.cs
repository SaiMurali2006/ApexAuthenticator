namespace Apex.Platform;

// For the one moment when the app has no window of its own: when it can't start.
public static class ErrorBox
{
    private const uint ErrorIcon = 0x10;

    public static void Show(string title, string message) => Native.MessageBoxW(0, message, title, ErrorIcon);
}
