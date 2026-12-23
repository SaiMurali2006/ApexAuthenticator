namespace Apex.Design;

// Everything drawn in the user's accent colour, for one theme. Guarantees 4.5:1 for On over every fill,
// and for Text over every surface and over Soft on a card, whatever accent the user picks.
public readonly record struct AccentPalette(Rgba Fill, Rgba FillHover, Rgba FillPressed, Rgba On, Rgba Text, Rgba Soft)
{
    // Offered in Settings, with their names. The first is the family's violet.
    public static readonly IReadOnlyList<(string Name, string Hex)> Presets =
    [
        ("Violet", "#7C73FF"), ("Blue", "#3D8BFF"), ("Teal", "#1FB6A8"), ("Green", "#27C065"),
        ("Orange", "#FFB347"), ("Coral", "#FF6B81"), ("Purple", "#D26AFF"), ("Grey", "#9C9C9C")
    ];

    private static readonly Rgba White = Rgba.Opaque(255, 255, 255);
    private static readonly Rgba NearBlack = Rgba.Opaque(16, 17, 26);

    // The surfaces are the opaque colours the accent is drawn on; soft chips sit on cards.
    internal static AccentPalette Build(Rgba accent, bool dark, Rgba window, Rgba card, Rgba cardHover, Rgba overlay)
    {
        var fill = ColorMath.ReachContrast(accent, 1.5, lighten: dark, card, overlay);
        var on = OnColor(fill);
        fill = ColorMath.ReachContrast(fill, 4.6, lighten: on == NearBlack, on);
        // Hover moves away from the text colour, so contrast only grows.
        var step = on == White ? -0.035 : 0.035;

        var soft = ColorMath.WithAlpha(accent, dark ? (byte)0x29 : (byte)0x24);
        var text = ColorMath.ReachContrast(accent, 4.6, lighten: dark, window, card, cardHover, overlay, ColorMath.Over(soft, card));
        return new(fill, ColorMath.ShiftLightness(fill, step), ColorMath.ShiftLightness(fill, step * 2), on, text, soft);
    }

    // Near-black or white, whichever reads better on the colour.
    // White wins from 3:1: the WCAG ratio overrates dark text on saturated mid-tones such as the default violet.
    public static Rgba OnColor(Rgba background) => ColorMath.Contrast(White, background) >= 3 ? White : NearBlack;
}
