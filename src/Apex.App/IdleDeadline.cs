namespace Apex.App;

// When an unlocked app nobody uses has to lock. The caller owns the timer.
// `uptime` must keep counting through sleep and ignore changes to the date and time.
public sealed class IdleDeadline(AppSettings settings, Func<TimeSpan> uptime)
{
    // Upper bound on how late a changed setting or a resume from sleep is noticed.
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(10);

    private TimeSpan _lastInput = uptime();

    public bool HasPassed => Remaining <= TimeSpan.Zero;

    // How long to wait before looking at HasPassed again.
    public TimeSpan NextCheck => HasPassed ? TimeSpan.Zero : Remaining < CheckEvery ? Remaining : CheckEvery;

    private TimeSpan Remaining => TimeSpan.FromMinutes(settings.AutoLockMinutes) - (uptime() - _lastInput);

    public void Restart() => _lastInput = uptime();

    // For every key press and mouse movement. False when it came too late, such as the first touch after a resume: lock instead.
    public bool TryExtend()
    {
        if (HasPassed) return false;
        Restart();
        return true;
    }
}
