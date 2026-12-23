namespace Apex.Platform;

public static class SystemClock
{
    // Keeps counting through sleep and ignores changes to the date and time.
    public static TimeSpan Uptime => TimeSpan.FromMilliseconds(Native.GetTickCount64());
}
