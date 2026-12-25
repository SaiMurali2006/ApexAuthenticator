namespace Apex.Design.Tests;

public sealed class AppMarkTests
{
    // A square hole in the middle of the shield's body.
    private static readonly AppMark Mark = new("M13,17 L19,17 L19,23 L13,23 Z");

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(32)]
    [InlineData(48)]
    [InlineData(256)]
    public void An_icon_has_clear_corners_the_shield_and_the_sign(int size)
    {
        var accent = Rgba.Opaque(0x7C, 0x73, 0xFF);
        var pixels = Mark.Render(size, accent);
        Assert.Equal(size * size * 4, pixels.Length);

        Rgba At(int x, int y) => new(pixels[(y * size + x) * 4 + 2], pixels[(y * size + x) * 4 + 1], pixels[(y * size + x) * 4], pixels[(y * size + x) * 4 + 3]);
        foreach (var (x, y) in new[] { (0, 0), (size - 1, 0), (0, size - 1), (size - 1, size - 1) }) Assert.Equal(0, At(x, y).A);
        Assert.Equal(accent, At(size / 2, size * 20 / 32));
        Assert.Equal(accent, At(size / 8, size / 2));
        Assert.Equal(AccentPalette.OnColor(accent), At(size * 10 / 32, size * 19 / 32));
        if (size >= 32) Assert.Equal(AccentPalette.OnColor(accent), At(size / 2, size * 6 / 32));
    }
}
