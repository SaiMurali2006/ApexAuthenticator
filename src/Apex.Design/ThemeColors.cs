namespace Apex.Design;

// The colours that don't depend on the accent. This is where they are decided: each system's own theme files copy them, and a test compares the copies.
// Colours with an alpha below 255 are laid over the window or an overlay.
public sealed record ThemeColors
{
    // Behind everything.
    public required Rgba Window { get; init; }
    public required Rgba Card { get; init; }
    public required Rgba CardHover { get; init; }
    public required Rgba CardStroke { get; init; }
    // Dialogs and menus.
    public required Rgba Overlay { get; init; }
    public required Rgba Toast { get; init; }
    // The empty part of a ring or meter.
    public required Rgba Track { get; init; }
    // A button that isn't the main one.
    public required Rgba Button { get; init; }
    public required Rgba ButtonHover { get; init; }
    public required Rgba ButtonPressed { get; init; }
    // What can be typed in or opened: text fields and drop-down lists.
    public required Rgba Field { get; init; }
    public required Rgba FieldStroke { get; init; }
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
        Window = new(0x0C, 0x0C, 0x0F, 0xFF),
        Card = new(0xFF, 0xFF, 0xFF, 0x0D),
        CardHover = new(0xFF, 0xFF, 0xFF, 0x17),
        CardStroke = new(0xFF, 0xFF, 0xFF, 0x17),
        Overlay = new(0x16, 0x16, 0x19, 0xFF),
        Toast = new(0x21, 0x21, 0x26, 0xFF),
        Track = new(0xFF, 0xFF, 0xFF, 0x24),
        Button = new(0xFF, 0xFF, 0xFF, 0x14),
        ButtonHover = new(0xFF, 0xFF, 0xFF, 0x1F),
        ButtonPressed = new(0xFF, 0xFF, 0xFF, 0x0D),
        Field = new(0xFF, 0xFF, 0xFF, 0x0A),
        FieldStroke = new(0xFF, 0xFF, 0xFF, 0x26),
        Text = new(0xFA, 0xFA, 0xFA, 0xFF),
        MutedText = new(0xA1, 0xA1, 0xAA, 0xFF),
        Danger = new(0xFF, 0x8F, 0x9E, 0xFF),
        DangerFill = new(0xD1, 0x3A, 0x50, 0xFF),
        DangerFillHover = new(0xC2, 0x32, 0x48, 0xFF),
        DangerFillPressed = new(0xAE, 0x2A, 0x3F, 0xFF),
        OnDangerFill = new(0xFF, 0xFF, 0xFF, 0xFF),
        Warning = new(0xFF, 0xC2, 0x4D, 0xFF),
        Success = new(0x4F, 0xD6, 0x9C, 0xFF),
    };

    // Dark for screens whose black pixels are off. It only changes the surfaces that aren't see-through; the others follow.
    public static ThemeColors Oled { get; } = Dark with
    {
        Window = new(0x00, 0x00, 0x00, 0xFF),
        Overlay = new(0x0C, 0x0C, 0x0E, 0xFF),
        Toast = new(0x18, 0x18, 0x1B, 0xFF),
    };

    public static ThemeColors Light { get; } = new()
    {
        Window = new(0xFF, 0xFF, 0xFF, 0xFF),
        Card = new(0xFF, 0xFF, 0xFF, 0xFF),
        CardHover = new(0xF6, 0xF6, 0xF9, 0xFF),
        CardStroke = new(0x1A, 0x1A, 0x2E, 0x1A),
        Overlay = new(0xFF, 0xFF, 0xFF, 0xFF),
        Toast = new(0xFF, 0xFF, 0xFF, 0xFF),
        Track = new(0x1A, 0x1A, 0x2E, 0x17),
        Button = new(0x1A, 0x1A, 0x2E, 0x0F),
        ButtonHover = new(0x1A, 0x1A, 0x2E, 0x1A),
        ButtonPressed = new(0x1A, 0x1A, 0x2E, 0x0A),
        Field = new(0xFF, 0xFF, 0xFF, 0xFF),
        FieldStroke = new(0x1A, 0x1A, 0x2E, 0x2B),
        Text = new(0x0B, 0x0B, 0x10, 0xFF),
        MutedText = new(0x62, 0x62, 0x6D, 0xFF),
        Danger = new(0xDC, 0x10, 0x41, 0xFF),
        DangerFill = new(0xE3, 0x1F, 0x46, 0xFF),
        DangerFillHover = new(0xD6, 0x00, 0x3C, 0xFF),
        DangerFillPressed = new(0xC4, 0x00, 0x36, 0xFF),
        OnDangerFill = new(0xFF, 0xFF, 0xFF, 0xFF),
        Warning = new(0xA9, 0x5B, 0x00, 0xFF),
        Success = new(0x00, 0x7F, 0x4E, 0xFF),
    };

    public AccentPalette Accent(Rgba accent) =>
        AccentPalette.Build(accent, this != Light, Window, ColorMath.Over(Card, Window), ColorMath.Over(CardHover, Window), Overlay);
}
