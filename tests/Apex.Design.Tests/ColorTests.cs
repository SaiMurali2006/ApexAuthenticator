namespace Apex.Design.Tests;

public sealed class ColorTests
{
    [Theory]
    [InlineData("#7C73FF", "#7C73FF")]
    [InlineData("7c73ff", "#7C73FF")]
    [InlineData(" #000000 ", "#000000")]
    public void Hex_colours_are_read(string text, string expected) =>
        Assert.Equal(expected, Rgba.TryParseHex(text, out var color) ? color.ToHex() : null);

    [Theory]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("#FFF")]
    [InlineData("#GGGGGG")]
    [InlineData("#+12345")]
    [InlineData("#7C73FF00")]
    public void Anything_else_is_refused(string text) => Assert.False(Rgba.TryParseHex(text, out _));

    [Fact]
    public void Contrast_matches_the_published_extremes()
    {
        var (black, white) = (Rgba.Opaque(0, 0, 0), Rgba.Opaque(255, 255, 255));
        Assert.Equal(21, ColorMath.Contrast(black, white), 3);
        Assert.Equal(1, ColorMath.Contrast(white, white), 3);
    }

    [Fact]
    public void Colours_survive_the_trip_through_oklch()
    {
        for (var i = 0; i < 4096; i += 7)
        {
            var color = Rgba.Opaque((byte)(i * 31), (byte)(i * 57), (byte)(i * 101));
            var (l, c, h) = ColorMath.ToOklch(color);
            var back = ColorMath.FromOklch(l, c, h);
            Assert.InRange(Math.Abs(color.R - back.R) + Math.Abs(color.G - back.G) + Math.Abs(color.B - back.B), 0, 3);
        }
    }
}
