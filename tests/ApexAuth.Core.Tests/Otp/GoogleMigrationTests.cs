using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;

namespace ApexAuth.Core.Tests.Otp;

public sealed class GoogleMigrationTests
{
    private const string Example = "CjEKCkhlbGxvId6tvu8SGEV4YW1wbGU6YWxpY2VAZ29vZ2xlLmNvbRoHRXhhbXBsZTAC";

    private static string Uri(params byte[] payload) =>
        GoogleMigration.Scheme + "offline?data=" + System.Uri.EscapeDataString(Convert.ToBase64String(payload));

    private static byte[] Entry(params byte[] entry) => [0x0a, (byte)entry.Length, .. entry];

    private static MigrationBatch Parse(string uri)
    {
        Assert.True(GoogleMigration.TryParse(uri, out var batch, out var error), error);
        Assert.Equal("", error);
        return batch;
    }

    private static List<Account> MakeAccounts(int count, int nameLength = 10) => Enumerable.Range(0, count).Select(i => new Account
    {
        Issuer = $"Issuer {i}", Name = $"user{i}".PadRight(nameLength, 'x'), Secret = [(byte)i, 0, 0xff, 62, 63, (byte)(i >> 8)],
    }).ToList();

    [Fact]
    public void ReadsTheWellKnownExample()
    {
        var batch = Parse(GoogleMigration.Scheme + "offline?data=" + Example);
        var account = Assert.Single(batch.Accounts);
        Assert.Equal(("Example", "alice@google.com"), (account.Issuer, account.Name));
        Assert.Equal("JBSWY3DPEHPK3PXP", Base32.Encode(account.Secret));
        Assert.Equal((OtpType.Totp, OtpHash.Sha1, 6, 30), (account.Type, account.Algorithm, account.Digits, account.Period));
        Assert.Equal((0, 1, 0, 0), (batch.BatchIndex, batch.BatchSize, batch.BatchId, batch.Unsupported));
    }

    [Fact]
    public void RoundTripsEveryRepresentableKind()
    {
        var originals = (from type in Enum.GetValues<OtpType>()
                         from hash in Enum.GetValues<OtpHash>()
                         from digits in new[] { 6, 8 }
                         select new Account
                         {
                             Issuer = "Ünï: 日本", Name = "a:b 🔑", Secret = [0xfb, 0xef, 0xbe, 0xff, 0], Type = type, Algorithm = hash,
                             Digits = digits, Counter = type == OtpType.Hotp ? long.MaxValue : 0,
                         }).ToList();

        var uris = GoogleMigration.Build(originals, out var unsupported);
        Assert.Empty(unsupported);
        var parsed = uris.SelectMany(u => Parse(u).Accounts).ToList();
        Assert.Equal(originals.Count, parsed.Count);
        foreach (var (a, b) in originals.Zip(parsed))
        {
            Assert.Equal((a.Issuer, a.Name, a.Type, a.Algorithm, a.Digits, a.Counter), (b.Issuer, b.Name, b.Type, b.Algorithm, b.Digits, b.Counter));
            Assert.Equal(a.Secret, b.Secret);
        }
    }

    [Fact]
    public void SplitsIntoOneBatch()
    {
        var uris = GoogleMigration.Build(MakeAccounts(25), out var unsupported);
        Assert.Empty(unsupported);
        Assert.Equal(3, uris.Count);
        var batches = uris.Select(Parse).ToList();
        Assert.Equal([0, 1, 2], batches.Select(b => b.BatchIndex));
        Assert.Equal([10, 10, 5], batches.Select(b => b.Accounts.Count));
        Assert.All(batches, b => Assert.Equal(3, b.BatchSize));
        Assert.Single(batches.Select(b => b.BatchId).Distinct());
        Assert.NotEqual(0, batches[0].BatchId);
        Assert.Equal(25, GoogleMigration.Build(MakeAccounts(25), out _, perCode: 1).Count);
        Assert.Empty(GoogleMigration.Build([], out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => GoogleMigration.Build([], out _, perCode: 0));
    }

    [Fact]
    public void KeepsCodesScannableWhenNamesAreLong()
    {
        var accounts = MakeAccounts(30, nameLength: 400);
        foreach (var account in accounts) account.Issuer = new string('日', 300);
        var uris = GoogleMigration.Build(accounts, out var unsupported);
        Assert.Empty(unsupported);
        Assert.All(uris, u => Assert.InRange(u.Length, 1, 2000));
        Assert.Equal(30, uris.Sum(u => Parse(u).Accounts.Count));
    }

    [Fact]
    public void WritesVersionOneInCanonicalOrder()
    {
        var uri = Assert.Single(GoogleMigration.Build([new Account { Issuer = "Me", Secret = [9] }], out _));
        var payload = Convert.FromBase64String(System.Uri.UnescapeDataString(uri[(uri.IndexOf('=') + 1)..]));
        byte[] expected = [.. Entry(0x0a, 1, 9, 0x12, 2, (byte)'M', (byte)'e', 0x1a, 2, (byte)'M', (byte)'e', 0x20, 1, 0x28, 1, 0x30, 2), 0x10, 1, 0x18, 1, 0x28];
        Assert.Equal(expected, payload[..expected.Length]);
    }

    [Fact]
    public void ReportsAccountsGoogleCannotHold()
    {
        Account[] accounts =
        [
            new() { Name = "ok", Secret = [1] },
            new() { Name = "period", Secret = [1], Period = 60 },
            new() { Name = "digits", Secret = [1], Digits = 7 },
            new() { Name = "empty" },
            new() { Name = "huge", Secret = new byte[5000] },
        ];
        var uri = Assert.Single(GoogleMigration.Build(accounts, out var unsupported));
        Assert.Equal("ok", Assert.Single(Parse(uri).Accounts).Name);
        Assert.Equal(["period", "digits", "empty", "huge"], unsupported.Select(a => a.Name));
    }

    [Fact]
    public void CountsUnsupportedEntries()
    {
        byte[] secret = [0x0a, 1, 9];
        var batch = Parse(Uri([
            .. Entry(secret),
            .. Entry([.. secret, 0x20, 4]),
            .. Entry([.. secret, 0x20, 9]),
            .. Entry([.. secret, 0x28, 3]),
            .. Entry([.. secret, 0x30, 3]),
            .. Entry(0x12, 1, (byte)'x')]));
        Assert.Single(batch.Accounts);
        Assert.Equal(5, batch.Unsupported);
        Assert.Equal(1, Parse(Uri(Entry([.. secret, 0x20, 4]))).Unsupported);
    }

    [Fact]
    public void SkipsUnknownFieldsAndReadsNegativeBatchIds()
    {
        byte[] unknown = [0x78, 0xff, 0x01, 0x79, 1, 2, 3, 4, 5, 6, 7, 8, 0x7a, 2, 0, 0, 0x7d, 1, 2, 3, 4];
        var batch = Parse(Uri([
            .. unknown, .. Entry([.. unknown, 0x0a, 1, 9]), 0x10, 2, 0x18, 3, 0x20, 1,
            0x28, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 1]));
        Assert.Single(batch.Accounts);
        Assert.Equal((1, 3, -1), (batch.BatchIndex, batch.BatchSize, batch.BatchId));
    }

    [Fact]
    public void AcceptsLooseBase64()
    {
        // The pattern encodes to "++++" at whichever of the three base64 alignments it lands on.
        byte[] plus = [0xfb, 0xef, 0xbe, 0];
        var account = new Account { Name = "a", Secret = [.. plus, .. plus, .. plus, 0xff, 0xff, 0xff] };
        var escaped = Assert.Single(GoogleMigration.Build([account], out _));
        var data = System.Uri.UnescapeDataString(escaped[(escaped.IndexOf('=') + 1)..]);
        Assert.Contains('+', data);
        Assert.Contains('/', data);
        foreach (var variant in new[]
        {
            data, data.Replace('+', ' '), data.Replace("+", "%20"), data.TrimEnd('='), data.Replace('+', '-').Replace('/', '_'),
        })
            Assert.Equal(account.Secret, Assert.Single(Parse($"OTPAUTH-MIGRATION://offline?x=1&data={variant}&y=2").Accounts).Secret);
    }

    public static TheoryData<byte[]> MalformedPayloads => new()
    {
        new byte[] { 0x0a },
        new byte[] { 0x0a, 5, 1 },
        new byte[] { 0x0a, 0xff, 0xff, 0xff, 0xff, 0x0f },
        new byte[] { 0x0a, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x01 },
        new byte[] { 0x10, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x02 },
        new byte[] { 0x10, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x01 },
        new byte[] { 0x00, 0x00 },
        new byte[] { 0x0b, 0x0c },
        new byte[] { 0x0e },
        new byte[] { 0x79, 1, 2 },
        new byte[] { 0x0a, 3, 0x0a, 9, 1 },
        new byte[] { 0x0a, 3, 0x0a, 1, 9, 0x18, 0xff, 0xff, 0xff, 0xff, 0x07 },
        new byte[] { 0x0a, 3, 0x0a, 1, 9, 0x18, 2, 0x20, 2 },
        new byte[] { 0x0a, 3, 0x0a, 1, 9, 0x20, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 1 },
    };

    [Theory]
    [MemberData(nameof(MalformedPayloads))]
    public void RejectsMalformedPayloads(byte[] payload) => AssertRejected(Uri(payload));

    [Theory]
    [InlineData("")]
    [InlineData("otpauth://totp/a?secret=JBSWY3DPEHPK3PXP")]
    [InlineData("otpauth-migration://")]
    [InlineData("otpauth-migration://offline")]
    [InlineData("otpauth-migration://offline?data=")]
    [InlineData("otpauth-migration://offline?data=%%%")]
    [InlineData("otpauth-migration://offline?data=A")]
    [InlineData("otpauth-migration://offline?data=EAE")]
    public void RejectsOtherText(string text) => AssertRejected(text);

    [Fact]
    public void RejectsOversizedText() => AssertRejected(Uri(new byte[100_000]));

    private static void AssertRejected(string text)
    {
        Assert.False(GoogleMigration.TryParse(text, out var batch, out var error));
        Assert.Empty(batch.Accounts);
        Assert.EndsWith(".", error);
    }

    [Fact]
    public void NeverThrowsOnRandomBytes()
    {
        var random = new Random(42);
        var valid = Convert.FromBase64String(Example);
        for (var i = 0; i < 20_000; i++)
        {
            byte[] payload;
            if (i % 2 == 0)
            {
                payload = new byte[random.Next(1, 80)];
                random.NextBytes(payload);
            }
            else
            {
                payload = (byte[])valid.Clone();
                for (var edits = random.Next(1, 5); edits > 0; edits--) payload[random.Next(payload.Length)] = (byte)random.Next(256);
            }
            if (GoogleMigration.TryParse(Uri(payload), out var batch, out var error))
            {
                Assert.All(batch.Accounts, a => Assert.Equal(a.Digits, OtpGenerator.Generate(a, DateTimeOffset.UnixEpoch).Length));
                Assert.InRange(batch.BatchIndex, 0, batch.BatchSize - 1);
            }
            else Assert.NotEmpty(error);
        }
    }

    [Fact]
    public void SurvivesInvalidUtf8AndSurrogates()
    {
        var parsed = Assert.Single(Parse(Uri(Entry(0x0a, 1, 9, 0x12, 3, 0xff, 0xfe, 0x41))).Accounts);
        Assert.EndsWith("A", parsed.Name);
        var uri = Assert.Single(GoogleMigration.Build([new Account { Name = "x\ud800y", Secret = [1] }], out _));
        Assert.Equal("x\ufffdy", Assert.Single(Parse(uri).Accounts).Name);
    }
}
