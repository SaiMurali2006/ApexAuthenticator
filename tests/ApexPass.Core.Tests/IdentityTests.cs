using Apex.Design;

namespace ApexPass.Core.Tests;

public sealed class IdentityTests
{
    // The name is part of the encryption, so changing it would lock everyone out.
    [Fact]
    public void The_name_never_changes() => Assert.Equal("ApexPass", ApexPassApp.Identity.Name);

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(256)]
    public void The_mark_shows_its_letter_at_every_size(int size)
    {
        Assert.True(Rgba.TryParseHex(ApexPassApp.Identity.DefaultAccent, out var accent));
        var pixels = ApexPassApp.Mark.Render(size, accent).Chunk(4).ToList();
        var on = AccentPalette.OnColor(accent);
        Assert.Contains(pixels, pixel => pixel is [_, _, _, 255] && pixel[0] == on.B && pixel[1] == on.G && pixel[2] == on.R);
        Assert.Contains(pixels, pixel => pixel is [_, _, _, 255] && pixel[0] == accent.B && pixel[1] == accent.G && pixel[2] == accent.R);
    }
}
