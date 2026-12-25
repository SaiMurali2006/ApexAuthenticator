namespace Apex.Design.Tests;

public sealed class ContrastTests
{
    private const double Readable = 4.5;

    private static readonly (string Name, ThemeColors Colors)[] Themes = [("dark", ThemeColors.Dark), ("OLED", ThemeColors.Oled), ("light", ThemeColors.Light)];

    // Every surface text can sit on.
    private static Rgba[] Surfaces(ThemeColors theme) =>
        [theme.Window, ColorMath.Over(theme.Card, theme.Window), ColorMath.Over(theme.CardHover, theme.Window), theme.Overlay];

    // The whole colour cube in coarse steps, plus the presets: 4096 + 8 accents.
    private static IEnumerable<Rgba> Accents()
    {
        for (var r = 0; r < 256; r += 17)
            for (var g = 0; g < 256; g += 17)
                for (var b = 0; b < 256; b += 17)
                    yield return Rgba.Opaque((byte)r, (byte)g, (byte)b);
        foreach (var (_, hex) in AccentPalette.Presets) yield return Rgba.TryParseHex(hex, out var preset) ? preset : throw new FormatException(hex);
    }

    [Fact]
    public void Any_accent_stays_readable_in_both_themes()
    {
        foreach (var (name, theme) in Themes)
            Parallel.ForEach(Accents(), accent =>
            {
                var palette = theme.Accent(accent);
                foreach (var fill in new[] { palette.Fill, palette.FillHover, palette.FillPressed })
                    AssertReadable(palette.On, fill, $"button text, {name}, {accent.ToHex()}");
                foreach (var surface in Surfaces(theme))
                    AssertReadable(palette.Text, surface, $"accent text, {name}, {accent.ToHex()}");
                AssertReadable(palette.Text, ColorMath.Over(palette.Soft, ColorMath.Over(theme.Card, theme.Window)), $"accent chip, {name}, {accent.ToHex()}");
            });
    }

    [Fact]
    public void Fixed_colours_are_readable_in_both_themes()
    {
        foreach (var (name, theme) in Themes)
        {
            foreach (var surface in Surfaces(theme))
                foreach (var text in new[] { theme.Text, theme.MutedText, theme.Danger, theme.Success })
                    AssertReadable(text, surface, $"{text.ToHex()} on {surface.ToHex()}, {name}");
            foreach (var fill in new[] { theme.DangerFill, theme.DangerFillHover, theme.DangerFillPressed })
                AssertReadable(theme.OnDangerFill, fill, $"danger button {fill.ToHex()}, {name}");
            AssertReadable(theme.Text, theme.Toast, $"toast, {name}");
            foreach (var surface in Surfaces(theme)) AssertReadable(theme.MutedText, ColorMath.Over(theme.Field, surface), $"field, {name}");
            foreach (var button in new[] { theme.Button, theme.ButtonHover, theme.ButtonPressed })
            {
                foreach (var surface in Surfaces(theme)) AssertReadable(theme.Text, ColorMath.Over(button, surface), $"button, {name}");
                // The check-up has buttons with a second line.
                AssertReadable(theme.MutedText, ColorMath.Over(button, theme.Overlay), $"second line of a button, {name}");
            }
        }
    }

    // Each system's theme files hold only dark and light, and repaint these three for OLED.
    [Fact]
    public void Oled_is_dark_with_three_other_surfaces()
    {
        var (dark, oled) = (ThemeColors.Dark, ThemeColors.Oled);
        Assert.Equal(Rgba.Opaque(0, 0, 0), oled.Window);
        Assert.Equal(dark, oled with { Window = dark.Window, Overlay = dark.Overlay, Toast = dark.Toast });
    }

    [Fact]
    public void Letters_on_avatars_are_readable()
    {
        var tiles = new HashSet<Rgba>();
        for (var i = 0; i < 500; i++)
            foreach (var dark in new[] { true, false })
            {
                var (fill, text) = AvatarColors.For($"Name {i}", dark);
                AssertReadable(text, fill, $"avatar {fill.ToHex()}");
                tiles.Add(fill);
            }
        Assert.Equal(24, tiles.Count);
        Assert.Equal(AvatarColors.For("GitHub", true), AvatarColors.For("github", true));
    }

    private static void AssertReadable(Rgba text, Rgba surface, string where)
    {
        var contrast = ColorMath.Contrast(text, surface);
        Assert.True(contrast >= Readable, $"{contrast:0.00}:1 for {where}");
    }
}
