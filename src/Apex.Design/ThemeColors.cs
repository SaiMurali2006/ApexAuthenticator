namespace Apex.Design;

// The colours that don't depend on the accent. This is where they are decided: each system's own theme files copy them, and a test compares the copies.
// Colours with an alpha below 255 are laid over the window or an overlay.
public sealed record ThemeColors
{
    // Behind everything when the system has no material of its own to show.
    public required Rgba Window { get; init; }
    public required Rgba Card { get; init; }
    public required Rgba CardHover { get; init; }
    public required Rgba CardStroke { get; init; }
    // Dialogs and menus.
    public required Rgba Overlay { get; init; }
    public required Rgba Toast { get; init; }
    // The empty part of a ring or meter.
    public required Rgba Track { get; init; }
    public required Rgba Text { get; init; }
    public required Rgba MutedText { get; init; }
    // Danger, Warning and Success are for text and icons on surfaces; DangerFill is for buttons.
    public required Rgba Danger { get; init; }
    public required Rgba DangerFill { get; init; }
    public required Rgba DangerFillHover { get; init; }
    public required Rgba DangerFillPressed { get; init; }
    public required Rgba OnDangerFill { get; init; }
    public required Rgba Warning { get; init; }
    public required Rgba Success { get; init; }

    public static ThemeColors Dark { get; } = new()
    {
        Window = new(0x20, 0x20, 0x20, 0xFF),
        Card = new(0xFF, 0xFF, 0xFF, 0x0F),
        CardHover = new(0xFF, 0xFF, 0xFF, 0x1A),
        CardStroke = new(0xFF, 0xFF, 0xFF, 0x14),
        Overlay = new(0x2B, 0x2B, 0x2E, 0xFF),
        Toast = new(0x37, 0x37, 0x3C, 0xFF),
        Track = new(0xFF, 0xFF, 0xFF, 0x1F),
        Text = new(0xF4, 0xF4, 0xF6, 0xFF),
        MutedText = new(0xA9, 0xA9, 0xB3, 0xFF),
        Danger = new(0xFF, 0x8F, 0x9E, 0xFF),
        DangerFill = new(0xD1, 0x3A, 0x50, 0xFF),
        DangerFillHover = new(0xC2, 0x32, 0x48, 0xFF),
        DangerFillPressed = new(0xAE, 0x2A, 0x3F, 0xFF),
        OnDangerFill = new(0xFF, 0xFF, 0xFF, 0xFF),
        Warning = new(0xFF, 0xC2, 0x4D, 0xFF),
        Success = new(0x4F, 0xD6, 0x9C, 0xFF),
    };

    public static ThemeColors Light { get; } = new()
    {
        Window = new(0xDA, 0xDA, 0xDA, 0xFF),
        Card = new(0xFF, 0xFF, 0xFF, 0xBF),
        CardHover = new(0xFF, 0xFF, 0xFF, 0xF2),
        CardStroke = new(0x00, 0x00, 0x00, 0x12),
        Overlay = new(0xFB, 0xFB, 0xFC, 0xFF),
        Toast = new(0xFF, 0xFF, 0xFF, 0xFF),
        Track = new(0x00, 0x00, 0x00, 0x1F),
        Text = new(0x1A, 0x1A, 0x1F, 0xFF),
        MutedText = new(0x5C, 0x5C, 0x66, 0xFF),
        Danger = new(0xA8, 0x1A, 0x33, 0xFF),
        DangerFill = new(0xC2, 0x2A, 0x42, 0xFF),
        DangerFillHover = new(0xAE, 0x20, 0x39, 0xFF),
        DangerFillPressed = new(0x9A, 0x18, 0x30, 0xFF),
        OnDangerFill = new(0xFF, 0xFF, 0xFF, 0xFF),
        Warning = new(0xA6, 0x62, 0x00, 0xFF),
        Success = new(0x08, 0x6A, 0x40, 0xFF),
    };

    public AccentPalette Accent(Rgba accent) =>
        AccentPalette.Build(accent, this == Dark, Window, ColorMath.Over(Card, Window), ColorMath.Over(CardHover, Window), Overlay);
}
