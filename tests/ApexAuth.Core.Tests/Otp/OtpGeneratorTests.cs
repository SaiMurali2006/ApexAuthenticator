using System.Text;
using System.Text.Json;
using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;
using ApexAuth.Core.Vault;

namespace ApexAuth.Core.Tests.Otp;

public sealed class OtpGeneratorTests
{
    private static byte[] Seed(int length) =>
        Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("1234567890", 7)))[..length];

    private static DateTimeOffset At(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds);

    [Fact]
    public void MatchesRfc4226AppendixD()
    {
        string[] expected = ["755224", "287082", "359152", "969429", "338314", "254676", "287922", "162583", "399871", "520489"];
        var account = new Account { Type = OtpType.Hotp, Secret = Seed(20) };
        for (var counter = 0; counter < expected.Length; counter++)
        {
            account.Counter = counter;
            Assert.Equal(expected[counter], OtpGenerator.Generate(account, At(0)));
        }
    }

    [Theory]
    [InlineData(59L, "94287082", "46119246", "90693936")]
    [InlineData(1111111109L, "07081804", "68084774", "25091201")]
    [InlineData(1111111111L, "14050471", "67062674", "99943326")]
    [InlineData(1234567890L, "89005924", "91819424", "93441116")]
    [InlineData(2000000000L, "69279037", "90698825", "38618901")]
    [InlineData(20000000000L, "65353130", "77737706", "47863826")]
    public void MatchesRfc6238AppendixB(long time, string sha1, string sha256, string sha512)
    {
        Assert.Equal(sha1, Generate(OtpHash.Sha1, 20));
        Assert.Equal(sha256, Generate(OtpHash.Sha256, 32));
        Assert.Equal(sha512, Generate(OtpHash.Sha512, 64));

        string Generate(OtpHash hash, int seedLength) =>
            OtpGenerator.Generate(new Account { Secret = Seed(seedLength), Algorithm = hash, Digits = 8 }, At(time));
    }

    [Fact]
    public void MatchesCodesFromTheOldApp()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "legacy-expected.json");
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var secrets = json.RootElement.GetProperty("Accounts").EnumerateArray()
            .ToDictionary(a => a.GetProperty("Label").GetString()!, a => a.GetProperty("Secret").GetString()!);

        var compared = 0;
        foreach (var entry in json.RootElement.GetProperty("Codes").EnumerateArray())
        {
            Assert.True(Base32.TryDecode(secrets[entry.GetProperty("Label").GetString()!], out var secret));
            var account = new Account { Secret = secret };
            foreach (var code in entry.GetProperty("Codes").EnumerateArray())
            {
                Assert.Equal(code.GetProperty("Code").GetString(), OtpGenerator.Generate(account, At(code.GetProperty("Time").GetInt64())));
                compared++;
            }
        }
        Assert.Equal(18, compared);
    }

    [Theory]
    [InlineData(6, "287082")]
    [InlineData(7, "4287082")]
    [InlineData(8, "94287082")]
    public void HonoursDigits(int digits, string expected) =>
        Assert.Equal(expected, OtpGenerator.Generate(new Account { Secret = Seed(20), Digits = digits }, At(59)));

    [Theory]
    [InlineData(1)]
    [InlineData(60)]
    [InlineData(300)]
    public void HonoursPeriod(int period)
    {
        var totp = new Account { Secret = Seed(20), Period = period };
        var hotp = new Account { Secret = Seed(20), Type = OtpType.Hotp, Counter = 7 };
        var expected = OtpGenerator.Generate(hotp, At(0));
        Assert.Equal(expected, OtpGenerator.Generate(totp, At(7L * period)));
        Assert.Equal(expected, OtpGenerator.Generate(totp, At(8L * period - 1)));
        Assert.NotEqual(expected, OtpGenerator.Generate(totp, At(8L * period)));
    }

    [Theory]
    [InlineData(5, 30)]
    [InlineData(9, 30)]
    [InlineData(6, 0)]
    [InlineData(6, 301)]
    public void RejectsUnsupportedSettings(int digits, int period) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OtpGenerator.Generate(new Account { Secret = Seed(20), Digits = digits, Period = period }, At(0)));

    [Theory]
    [InlineData("123456", "123 456")]
    [InlineData("1234567", "123 4567")]
    [InlineData("12345678", "1234 5678")]
    [InlineData("", "")]
    [InlineData("12", "12")]
    public void FormatsForDisplay(string code, string expected) => Assert.Equal(expected, OtpGenerator.Format(code));

    [Theory]
    [InlineData(0, 30, 1.0)]
    [InlineData(15_000, 15, 0.5)]
    [InlineData(29_000, 1, 1 / 30.0)]
    [InlineData(29_999, 1, 1 / 30_000.0)]
    [InlineData(30_000, 30, 1.0)]
    public void CountsDown(long milliseconds, int seconds, double fraction)
    {
        var now = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        var account = new Account();
        Assert.Equal(seconds, OtpGenerator.RemainingSeconds(account, now));
        Assert.Equal(fraction, OtpGenerator.RemainingFraction(account, now), 6);
    }

    [Fact]
    public void SurvivesExtremeTimes()
    {
        var account = new Account { Secret = Seed(20) };
        foreach (var now in new[] { DateTimeOffset.MinValue, At(-1), At(-31), DateTimeOffset.MaxValue })
        {
            Assert.Equal(6, OtpGenerator.Generate(account, now).Length);
            Assert.InRange(OtpGenerator.RemainingSeconds(account, now), 1, 30);
            Assert.InRange(OtpGenerator.RemainingFraction(account, now), 0.0, 1.0);
        }
    }
}

public sealed class StoredAccountTests
{
    // An account that can be stored but not shown would keep the user out of all their codes.
    [Theory]
    [InlineData(OtpType.Totp)]
    [InlineData(OtpType.Hotp)]
    public void Every_account_a_vault_accepts_can_make_a_code(OtpType type)
    {
        foreach (var digits in Enumerable.Range(-1, 12))
            foreach (var period in new[] { int.MinValue, -1, 0, 1, 2, 30, 299, 300, 301, int.MaxValue })
                foreach (var counter in new[] { -1, 0, long.MaxValue })
                {
                    var account = new Account { Issuer = "A", Secret = [1, 2, 3], Type = type, Digits = digits, Period = period, Counter = counter };
                    try { PayloadCodec.Validate(account); }
                    catch (ArgumentException) { continue; }
                    Assert.Equal(digits, OtpGenerator.Generate(account, DateTimeOffset.UnixEpoch.AddDays(20000)).Length);
                    Assert.InRange(OtpGenerator.RemainingFraction(account, DateTimeOffset.UnixEpoch.AddDays(20000)), 0, 1);
                }
    }
}
