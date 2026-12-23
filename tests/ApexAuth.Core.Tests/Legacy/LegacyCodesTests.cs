using System.Text.Json;
using Apex.Otp;

namespace ApexAuth.Core.Tests.Legacy;

public sealed class LegacyCodesTests
{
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
                var time = DateTimeOffset.FromUnixTimeSeconds(code.GetProperty("Time").GetInt64());
                Assert.Equal(code.GetProperty("Code").GetString(), OtpGenerator.Generate(account, time));
                compared++;
            }
        }
        Assert.Equal(18, compared);
    }
}
