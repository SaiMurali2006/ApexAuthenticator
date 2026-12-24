namespace Apex.Design;

// A movement that ends in a bounce. The lower Damping, the more it bounces; at 1 it doesn't.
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
        if (Damping >= 1) return Math.Exp(-time) * (1 + time);
        var frequency = Math.Sqrt(1 - Damping * Damping);
        return Math.Exp(-Damping * time) * (Math.Cos(frequency * time) + Damping / frequency * Math.Sin(frequency * time));
    }
}

// The movements of the family, the same on every system. Names ending in Ms are times, in By distances in pixels, in From sizes or
// opacities at the start.
public static class Motion
{
    public const double FadeInMs = 160;
    public const double FadeOutMs = 130;
    // A card's surface lights up under the pointer.
    public const double HoverMs = 120;

    // Something appears: it rises into place, and grows if it is a dialog, a message or the whole window.
    public static Spring Rise { get; } = new(0.62, 60);
    public static Spring Grow { get; } = new(0.55, 55);
    public const double RiseBy = 14;
    public const double DialogRiseBy = 18, DialogGrowFrom = 0.86;
    public const double ToastRiseBy = 26, ToastGrowFrom = 0.86;
    public const double WindowRiseBy = 28, WindowGrowFrom = 0.96;
    // A page that covers another one, such as Settings.
    public const double PageRiseBy = 24;
    // Something leaves: it drops while it fades.
    public const double DropBy = 8, ToastDropBy = 10;

    // Between two cards of a list that appears, for the first few of them.
    public const double StaggerMs = 35;
    public const int StaggeredItems = 10;
    // The words of a recovery phrase, one after the other.
    public const double WordRiseBy = 10, WordDelayMs = 60, WordStaggerMs = 20;

    public static Spring Press { get; } = new(0.9, 16);
    public static Spring Release { get; } = new(0.42, 45);
    // Styles.xaml repeats the size of a pressed button.
    public const double PressedButton = 0.95, PressedCard = 0.97;

    // "Yes, again": something is copied that was copied a moment ago.
    public static Spring Pulse { get; } = new(0.42, 45);
    // A code changed: its new digits roll in one after the other, never fully hidden.
    public static Spring Roll { get; } = new(0.5, 42);
    public const double RollBy = 9, RollStaggerMs = 16, RollFadeMs = 110, RollFadeFrom = 0.35;
    // The arrow of "next code" turns once.
    public static Spring Spin { get; } = new(0.7, 75);

    // "Copied" takes the place of a card's text for a moment: one leaves, the other arrives, and the check mark pops.
    public static Spring SwapOut { get; } = new(1, 30);
    public static Spring SwapIn { get; } = new(0.5, 45);
    public static Spring Pop { get; } = new(0.4, 45);
    public const double SwapOutBy = 10, SwapOutMs = 90, SwapInBy = 14, SwapInMs = 140, PopFrom = 0.3, CopiedMs = 1100;

    // Cards make room for one that is dragged, and settle when it is dropped.
    public const double MakeRoomMs = 220;

    // A wrong password.
    public static Spring Shake { get; } = new(0.17, 15);
    // The bars of the password meter, one after the other. They empty all at once.
    public static Spring Fill { get; } = new(0.6, 50);
    public static Spring Empty { get; } = new(1, 25);
    public const double FillStaggerMs = 40;

    // A section opens and takes everything below along. Closing doesn't bounce.
    public static Spring Open { get; } = new(0.72, 42);
    public static Spring Close { get; } = new(0.99, 28);

    // The countdown ring turns red.
    public const double RingColorMs = 250;
}
