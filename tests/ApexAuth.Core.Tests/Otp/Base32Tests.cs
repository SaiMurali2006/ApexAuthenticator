using System.Text;
using ApexAuth.Core.Otp;

namespace ApexAuth.Core.Tests.Otp;

public sealed class Base32Tests
{
    // RFC 4648 section 10, without padding.
    [Theory]
    [InlineData("f", "MY")]
    [InlineData("fo", "MZXQ")]
    [InlineData("foo", "MZXW6")]
    [InlineData("foob", "MZXW6YQ")]
    [InlineData("fooba", "MZXW6YTB")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void MatchesRfcVectors(string plain, string encoded)
    {
        var bytes = Encoding.ASCII.GetBytes(plain);
        Assert.Equal(encoded, Base32.Encode(bytes));
        Assert.True(Base32.TryDecode(encoded, out var decoded));
        Assert.Equal(bytes, decoded);
        Assert.True(Base32.TryDecode(encoded.PadRight((encoded.Length + 7) / 8 * 8, '='), out decoded));
        Assert.Equal(bytes, decoded);
    }

    [Theory]
    [InlineData("jbsw y3dp ehpk 3pxp")]
    [InlineData("JBSW-Y3DP-EHPK-3PXP")]
    [InlineData("  JBSWY3DPEHPK3PXP==== ")]
    [InlineData("JBSWY3DP\u00a0EHPK3PXP\r\n")]
    public void IgnoresFormatting(string text)
    {
        Assert.True(Base32.TryDecode(text, out var bytes));
        Assert.Equal("JBSWY3DPEHPK3PXP", Base32.Encode(bytes));
    }

    [Fact]
    public void ToleratesNonZeroTrailingBits()
    {
        Assert.True(Base32.TryDecode("MZ", out var bytes));
        Assert.Equal("f"u8.ToArray(), bytes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("====")]
    [InlineData("- -")]
    [InlineData("JBSWY3D0")]
    [InlineData("JBSWY3D1")]
    [InlineData("JBSWY3D8")]
    [InlineData("JBSW=Y3DP")]
    [InlineData("JBSWY3D!")]
    [InlineData("JBSWY3D\u017f")]
    [InlineData("JBSWY3D\u212a")]
    [InlineData("JBSWY3D\ud800")]
    [InlineData("A")]
    [InlineData("AAA")]
    [InlineData("AAAAAA")]
    [InlineData("AAAAAAAAA")]
    public void RejectsInvalidText(string text)
    {
        Assert.False(Base32.TryDecode(text, out var bytes));
        Assert.Empty(bytes);
    }

    [Fact]
    public void RoundTripsEveryLength()
    {
        var random = new Random(1);
        Assert.Equal("", Base32.Encode([]));
        for (var length = 1; length <= 130; length++)
        {
            var bytes = new byte[length];
            random.NextBytes(bytes);
            Assert.True(Base32.TryDecode(Base32.Encode(bytes), out var decoded));
            Assert.Equal(bytes, decoded);
        }
    }
}
