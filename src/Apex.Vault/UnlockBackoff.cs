namespace Apex.Vault;

// Delays guesses from the fifth wrong password or phrase on: 1, 2, 4 … 60 s. Lives as long as the process, across lock and unlock.
public sealed class UnlockBackoff
{
    private const int FreeFailures = 4;
    private const int MaxSeconds = 60;
    // Monotonic, so changing the system clock doesn't skip the wait.
    private readonly Func<long> _milliseconds;
    private int _failures;
    private long _until;

    public UnlockBackoff() : this(() => Environment.TickCount64)
    {
    }

    internal UnlockBackoff(Func<long> milliseconds) => _milliseconds = milliseconds;

    public int RemainingSeconds => (int)Math.Max(0, (_until - _milliseconds() + 999) / 1000);

    public void AddFailure()
    {
        _failures++;
        if (_failures > FreeFailures)
            _until = _milliseconds() + 1000 * Math.Min(MaxSeconds, 1 << Math.Min(6, _failures - FreeFailures - 1));
    }

    public void Reset() => (_failures, _until) = (0, 0);
}
