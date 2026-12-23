using System.Security.Cryptography;

namespace ApexAuth.Core.Legacy;

// Decryption only: v1 vaults are never written.
internal static class Fernet
{
    private const byte Version = 0x80;
    private const int TimestampSize = 8;
    private const int BlockSize = 16;
    private const int HeaderSize = 1 + TimestampSize + BlockSize;
    private const int TagSize = 32;

    // False when the MAC doesn't match, which means a wrong key or an altered token.
    // Throws FormatException when the text isn't a Fernet token at all. The caller zeroes the plaintext.
    public static bool TryDecrypt(ReadOnlySpan<byte> key, string token, out byte[] plaintext)
    {
        if (key.Length != 32) throw new ArgumentException("Fernet key must be 32 bytes.");

        var raw = Base64UrlDecode(token);
        var ciphertextLength = raw.Length - HeaderSize - TagSize;
        if (ciphertextLength < BlockSize || ciphertextLength % BlockSize != 0 || raw[0] != Version)
            throw new FormatException("Not a Fernet token.");

        plaintext = [];
        var body = raw.AsSpan(0, raw.Length - TagSize);
        if (!CryptographicOperations.FixedTimeEquals(HMACSHA256.HashData(key[..16], body), raw.AsSpan(body.Length)))
            return false;

        var encryptionKey = key[16..].ToArray();
        try
        {
            using var aes = Aes.Create();
            aes.Key = encryptionKey;
            plaintext = aes.DecryptCbc(body[HeaderSize..], body.Slice(1 + TimestampSize, BlockSize));
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(encryptionKey);
        }
    }

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.TrimEnd('=').Replace('-', '+').Replace('_', '/');
        padded += new string('=', (4 - padded.Length % 4) % 4);
        return Convert.FromBase64String(padded);
    }
}
