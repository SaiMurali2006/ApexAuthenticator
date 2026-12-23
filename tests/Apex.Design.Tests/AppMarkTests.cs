namespace Apex.Design.Tests;

public sealed class AppMarkTests
{
    // The lower half of the square.
    private sealed class Half : AppMark
    {
        public override string PathData => "M0,16 L32,16 L32,32 L0,32 Z";
        protected override Func<float, float, bool> Shape(float margin, float side) => (_, y) => y >= margin + side / 2;
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(32)]
    [InlineData(48)]
    [InlineData(256)]
    public void An_icon_has_clear_corners_the_accent_and_the_shape(int size)
    {
        var accent = Rgba.Opaque(0x7C, 0x73, 0xFF);
        var pixels = new Half().Render(size, accent);
        Assert.Equal(size * size * 4, pixels.Length);

        Rgba At(int x, int y) => new(pixels[(y * size + x) * 4 + 2], pixels[(y * size + x) * 4 + 1], pixels[(y * size + x) * 4], pixels[(y * size + x) * 4 + 3]);
        foreach (var (x, y) in new[] { (0, 0), (size - 1, 0), (0, size - 1), (size - 1, size - 1) }) Assert.Equal(0, At(x, y).A);
        Assert.Equal(accent, At(size / 2, size / 4));
        Assert.Equal(AccentPalette.OnColor(accent), At(size / 2, size * 3 / 4));
    }
}
