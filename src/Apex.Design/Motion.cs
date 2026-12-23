namespace Apex.Design;

// A movement that ends in a bounce. The lower Damping (below 1), the more it bounces.
// PeriodMs is the inverse of the angular frequency: one bounce takes about 6.3 periods.
public readonly record struct Spring(double Damping, double PeriodMs)
{
    // By then it has almost stopped.
    public double SettleMs => 4 * PeriodMs / Damping;

    // How much of the way is left after this time: 1 at the start, below 0 while it swings past the end.
    // For anything the system can't move with a spring of its own.
    public double Left(double milliseconds)
    {
        var time = milliseconds / PeriodMs;
        var frequency = Math.Sqrt(1 - Damping * Damping);
        return Math.Exp(-Damping * time) * (Math.Cos(frequency * time) + Damping / frequency * Math.Sin(frequency * time));
    }
}

// The movements of the family, the same on every system.
public static class Motion
{
    public const double FadeInMs = 160;
    public const double FadeOutMs = 130;
    // Between two cards of a list that appears, for the first few of them.
    public const double StaggerMs = 35;
    public const int StaggeredItems = 10;

    // Something appears: it rises into place, and grows if it is a dialog.
    public static Spring Rise { get; } = new(0.62, 60);
    public static Spring Grow { get; } = new(0.55, 55);
    public static Spring Press { get; } = new(0.9, 16);
    public static Spring Release { get; } = new(0.42, 45);
    // A code changed.
    public static Spring Pulse { get; } = new(0.42, 45);
    // A wrong password.
    public static Spring Shake { get; } = new(0.17, 15);
    // A section opens and takes everything below along. Closing doesn't bounce.
    public static Spring Open { get; } = new(0.72, 42);
    public static Spring Close { get; } = new(0.99, 28);
}
