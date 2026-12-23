using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;

namespace ApexAuth.Core.Tests.Otp;

public sealed class OtpAuthUriTests
{
    private const string Secret = "JBSWY3DPEHPK3PXP";

    private static Account Parse(string uri)
    {
        Assert.True(OtpAuthUri.TryParse(uri, out var account, out var error), error);
        Assert.Equal("", error);
        return account;
    }

    [Fact]
    public void ReadsEveryParameter()
    {
        var account = Parse($"otpauth://totp/ACME%20Co:john.doe@email.com?secret={Secret}&issuer=ACME%20Co&algorithm=SHA512&digits=8&period=60");
        Assert.Equal("ACME Co", account.Issuer);
        Assert.Equal("john.doe@email.com", account.Name);
        Assert.Equal(Secret, Base32.Encode(account.Secret));
        Assert.Equal((OtpType.Totp, OtpHash.Sha512, 8, 60), (account.Type, account.Algorithm, account.Digits, account.Period));
    }

    [Fact]
    public void UsesDefaults()
    {
        var account = Parse($"  OTPAUTH://TOTP/alice?SECRET={Secret.ToLowerInvariant()}&image=https%3A%2F%2Fexample.com%2Fa.png&x&=y  ");
        Assert.Equal(("", "alice"), (account.Issuer, account.Name));
        Assert.Equal((OtpType.Totp, OtpHash.Sha1, 6, 30), (account.Type, account.Algorithm, account.Digits, account.Period));
    }

    [Theory]
    [InlineData("Example:alice", null, "Example", "alice")]
    [InlineData("Example%3Aalice", null, "Example", "alice")]
    [InlineData("Example:%20alice", null, "Example", "alice")]
    [InlineData("Example%3A%20alice", "Example", "Example", "alice")]
    [InlineData("Old:alice", "New", "New", "alice")]
    [InlineData("example:alice", "Example", "Example", "alice")]
    [InlineData("alice", "My+Company", "My Company", "alice")]
    [InlineData("alice+tag@example.com", "Example", "Example", "alice+tag@example.com")]
    [InlineData("A%3AB:alice", "A%3AB", "A:B", "alice")]
    [InlineData("AWS:arn:aws:iam", "AWS", "AWS", "arn:aws:iam")]
    [InlineData("", "Example", "Example", "")]
    [InlineData("%C3%9Cn%C3%AFc%C3%B6d%C3%A9:%E6%97%A5%E6%9C%AC", null, "Ünïcödé", "日本")]
    [InlineData("Ünïcödé:日本", null, "Ünïcödé", "日本")]
    [InlineData("100%:alice", null, "100%", "alice")]
    [InlineData("Ex%00am%0Aple:al%1Bice", null, "Example", "alice")]
    [InlineData("%E2%80%AEelpmaxE:alice", null, "elpmaxE", "alice")]
    public void ReadsNames(string label, string? issuer, string expectedIssuer, string expectedName)
    {
        var account = Parse($"otpauth://totp/{label}?secret={Secret}{(issuer is null ? "" : "&issuer=" + issuer)}");
        Assert.Equal((expectedIssuer, expectedName), (account.Issuer, account.Name));
    }

    [Theory]
    [InlineData("SHA1", OtpHash.Sha1)]
    [InlineData("sha-1", OtpHash.Sha1)]
    [InlineData("sha256", OtpHash.Sha256)]
    [InlineData("SHA-256", OtpHash.Sha256)]
    [InlineData("Sha-512", OtpHash.Sha512)]
    [InlineData("", OtpHash.Sha1)]
    public void ReadsAlgorithmNames(string name, OtpHash expected) =>
        Assert.Equal(expected, Parse($"otpauth://totp/a?secret={Secret}&algorithm={name}").Algorithm);

    [Theory]
    [InlineData("&counter=0", 0)]
    [InlineData("&counter=9223372036854775807", long.MaxValue)]
    [InlineData("", 0)]
    public void ReadsHotpCounter(string counter, long expected)
    {
        var account = Parse($"otpauth://hotp/a?secret={Secret}{counter}");
        Assert.Equal((OtpType.Hotp, expected), (account.Type, account.Counter));
    }

    [Fact]
    public void CapsNamesWithoutSplittingACharacter()
    {
        var account = Parse($"otpauth://totp/{new string('a', 127)}%F0%9F%94%91?secret={Secret}&issuer={new string('b', 500)}");
        Assert.Equal(new string('a', 127), account.Name);
        Assert.Equal(128, account.Issuer.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("https://example.com/?secret=JBSWY3DPEHPK3PXP")]
    [InlineData("otpauth-migration://offline?data=AA")]
    [InlineData("otpauth://")]
    [InlineData("otpauth://totp")]
    [InlineData("otpauth://totp/a")]
    [InlineData("otpauth://totp/a?")]
    [InlineData("otpauth://totp/a?secret=")]
    [InlineData("otpauth://totp/a?secret=JBSWY3D0")]
    [InlineData("otpauth://steam/a?secret=JBSWY3DPEHPK3PXP")]
    [InlineData("otpauth://yaotp/a?secret=JBSWY3DPEHPK3PXP")]
    [InlineData("otpauth://totp/a?secret=JBSWY3DPEHPK3PXP&algorithm=MD5")]
    [InlineData("otpauth://totp/a?secret=JBSWY3DPEHPK3PXP&digits=5")]
    [InlineData("otpauth://totp/a?secret=JBSWY3DPEHPK3PXP&digits=9")]
    [InlineData("otpauth://totp/a?secret=JBSWY3DPEHPK3PXP&digits=-6")]
    [InlineData("otpauth://totp/a?secret=JBSWY3DPEHPK3PXP&digits=six")]
    [InlineData("otpauth://totp/a?secret=JBSWY3DPEHPK3PXP&period=0")]
    [InlineData("otpauth://totp/a?secret=JBSWY3DPEHPK3PXP&period=301")]
    [InlineData("otpauth://totp/a?secret=JBSWY3DPEHPK3PXP&period=99999999999999999999")]
    [InlineData("otpauth://hotp/a?secret=JBSWY3DPEHPK3PXP&counter=-1")]
    [InlineData("otpauth://hotp/a?secret=JBSWY3DPEHPK3PXP&counter=9223372036854775808")]
    public void RejectsWithAPlainSentence(string text)
    {
        Assert.False(OtpAuthUri.TryParse(text, out var account, out var error));
        Assert.Empty(account.Secret);
        Assert.EndsWith(".", error);
        Assert.InRange(error.Length, 10, 100);
        Assert.DoesNotContain("JBSWY", error);
    }

    [Fact]
    public void RejectsOversizedText() =>
        Assert.False(OtpAuthUri.TryParse($"otpauth://totp/a?secret={Secret}&x={new string('a', 10_000)}", out _, out _));

    [Theory]
    [InlineData("Example", "alice@example.com")]
    [InlineData("", "alice")]
    [InlineData("A & B: c/d?e#f=g%h+i", "x:y z&=?#%+/")]
    [InlineData("Ünïcödé 日本", "🔑 key")]
    public void RoundTrips(string issuer, string name)
    {
        foreach (var type in Enum.GetValues<OtpType>())
        foreach (var hash in Enum.GetValues<OtpHash>())
        foreach (var digits in new[] { 6, 7, 8 })
        {
            var original = new Account
            {
                Issuer = issuer, Name = name, Secret = [1, 2, 3, 250, 251], Type = type, Algorithm = hash, Digits = digits,
                Period = type == OtpType.Totp ? 45 : 30, Counter = type == OtpType.Hotp ? 12 : 0,
            };
            var uri = OtpAuthUri.Build(original);
            Assert.All(uri, c => Assert.True(char.IsAscii(c)));
            var parsed = Parse(uri);
            Assert.Equal((issuer, name, type, hash, digits), (parsed.Issuer, parsed.Name, parsed.Type, parsed.Algorithm, parsed.Digits));
            Assert.Equal((original.Period, original.Counter), (parsed.Period, parsed.Counter));
            Assert.Equal(original.Secret, parsed.Secret);
        }
    }

    [Fact]
    public void BuildsTheDocumentedForm()
    {
        Base32.TryDecode(Secret, out var secret);
        var account = new Account { Issuer = "ACME Co", Name = "john", Secret = secret };
        Assert.Equal($"otpauth://totp/ACME%20Co:john?secret={Secret}&issuer=ACME%20Co&algorithm=SHA1&digits=6&period=30", OtpAuthUri.Build(account));
        account.Name = "";
        Assert.StartsWith("otpauth://totp/ACME%20Co?", OtpAuthUri.Build(account));
        account.Name = "\ud800";
        Assert.True(OtpAuthUri.TryParse(OtpAuthUri.Build(account), out _, out _));
    }

    [Fact]
    public void NeverThrowsOnMutatedText()
    {
        var random = new Random(7);
        var valid = $"otpauth://hotp/ACME%20Co:john?secret={Secret}&issuer=ACME%20Co&algorithm=SHA1&digits=6&counter=30";
        for (var i = 0; i < 20_000; i++)
        {
            var text = valid.ToCharArray();
            for (var edits = random.Next(1, 6); edits > 0; edits--)
                text[random.Next(text.Length)] = random.Next(4) == 0 ? (char)random.Next(0x10000) : "%&=:/?#+-0a"[random.Next(11)];
            if (OtpAuthUri.TryParse(new string(text), out var account, out var error)) Assert.NotEmpty(account.Secret);
            else Assert.NotEmpty(error);
        }
    }
}
