using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ApexAuth.Core.Legacy;

namespace ApexAuth.Core.Tests.Legacy;

// Writes v1 files the way the WPF app did, at a cost low enough for tests.
internal static class LegacyVaultWriter
{
    public static JsonObject Write(string password, string payloadJson, int n = 16, int r = 8, int p = 1)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return new JsonObject
        {
            ["App"] = "ApexAuth", ["Version"] = 1, ["Kdf"] = "scrypt", ["Salt"] = Convert.ToBase64String(salt),
            ["N"] = n, ["R"] = r, ["P"] = p,
            ["Token"] = Encrypt(Scrypt.DeriveKey(password, salt, n, r, p), Encoding.UTF8.GetBytes(payloadJson))
        };
    }

    public static string Payload(params (string? Label, string? Secret)[] accounts) => JsonSerializer.Serialize(new
    {
        Version = 1,
        Accounts = accounts.Select(a => new { Id = Guid.NewGuid(), a.Label, a.Secret, CreatedUtc = new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc) })
    });

    private static string Encrypt(byte[] key, byte[] plaintext)
    {
        using var aes = Aes.Create();
        aes.Key = key[16..];
        var iv = RandomNumberGenerator.GetBytes(16);
        var timestamp = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(timestamp, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        byte[] body = [0x80, .. timestamp, .. iv, .. aes.EncryptCbc(plaintext, iv)];
        byte[] token = [.. body, .. HMACSHA256.HashData(key.AsSpan(0, 16), body)];
        return Convert.ToBase64String(token).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
