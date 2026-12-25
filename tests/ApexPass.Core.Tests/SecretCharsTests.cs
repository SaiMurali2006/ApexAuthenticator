using static ApexPass.Core.Tests.TestEntries;

namespace ApexPass.Core.Tests;

public sealed class SecretCharsTests
{
    [Theory]
    [InlineData("")]
    [InlineData("Grüße 🎉 pass")]
    public void A_secret_can_be_read_as_text(string text) => Assert.Equal(text, SecretChars.Read(Utf8(text), read => read.ToString()));
}
