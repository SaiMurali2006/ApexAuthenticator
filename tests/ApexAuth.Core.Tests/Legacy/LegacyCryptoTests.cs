using System.Text;
using ApexAuth.Core.Legacy;

namespace ApexAuth.Core.Tests.Legacy;

public sealed class LegacyCryptoTests
{
    // RFC 7914 section 12. The fourth vector needs 1 GiB and is left out.
    [Theory]
    [InlineData("", "", 16, 1, 1,
        "77d6576238657b203b19ca42c18a0497f16b4844e3074ae8dfdffa3fede21442fcd0069ded0948f8326a753a0fc81f17e8d3e0fb2e0d3628cf35e20c38d18906")]
    [InlineData("password", "NaCl", 1024, 8, 16,
        "fdbabe1c9d3472007856e7190d01e9fe7c6ad7cbc8237830e77376634b3731622eaf30d92e22a3886ff109279d9830dac727afb94a83ee6d8360cbdfa2cc0640")]
    [InlineData("pleaseletmein", "SodiumChloride", 16384, 8, 1,
        "7023bdcb3afd7348461c06cd81fd38ebfda8fbba904f8e3ea9b543f6545da1f2d5432955613f0fcf62d49705242a9af9e61e85dc0d651e40dfcf017b45575887")]
    public void Scrypt_matches_the_rfc_vectors(string password, string salt, int n, int r, int p, string expected) =>
        Assert.Equal(expected, Convert.ToHexString(Scrypt.DeriveKey(password, Encoding.UTF8.GetBytes(salt), n, r, p, 64)).ToLowerInvariant());

    // From the Fernet specification's verify.json.
    private const string SpecToken = "gAAAAAAdwJ6wAAECAwQFBgcICQoLDA0ODy021cpGVWKZ_eEwCGM4BLLF_5CV9dOPmrhuVUPgJobwOz7JcbmrR64jVmpU4IwqDA==";
    private static readonly byte[] SpecKey = Convert.FromBase64String("cw/0x689RpI+jtRR7oE8h/eQsKImvJapLeSbXpwF4e4=");

    [Fact]
    public void Fernet_opens_the_specification_token()
    {
        Assert.True(Fernet.TryDecrypt(SpecKey, SpecToken, out var plaintext));
        Assert.Equal("hello"u8.ToArray(), plaintext);
        Assert.True(Fernet.TryDecrypt(SpecKey, SpecToken.TrimEnd('='), out _));
    }

    [Fact]
    public void Fernet_refuses_a_wrong_key_or_an_altered_token()
    {
        var wrongKey = SpecKey.ToArray();
        wrongKey[0] ^= 1;
        Assert.False(Fernet.TryDecrypt(wrongKey, SpecToken, out var plaintext));
        Assert.Empty(plaintext);
        Assert.False(Fernet.TryDecrypt(SpecKey, SpecToken.Replace("LLF", "LLG"), out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("gAAAAA")]
    [InlineData("not a token")]
    [InlineData("AAAAAAAdwJ6wAAECAwQFBgcICQoLDA0ODy021cpGVWKZ_eEwCGM4BLLF_5CV9dOPmrhuVUPgJobwOz7JcbmrR64jVmpU4IwqDA==")]
    [InlineData("gAAAAAAdwJ6wAAECAwQFBgcICQoLDA0ODy021cpGVWKZ_eEwCGM4BLLF_5CV9dOPmrhuVUPgJobwOz7JcbmrR64jVmpU4Iwq")]
    public void Fernet_reports_text_that_is_not_a_token(string token) =>
        Assert.Throws<FormatException>(() => Fernet.TryDecrypt(SpecKey, token, out _));
}
