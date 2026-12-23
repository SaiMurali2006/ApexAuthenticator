using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using ApexAuth.Core.Models;
using ApexAuth.Core.Vault;

namespace ApexAuth.Core.Legacy;

// Reads vaults and backups written by the WPF app: scrypt -> Fernet -> JSON.
internal static class LegacyVault
{
    public const int Version = 1;

    private const int SaltSize = 16;
    private const int MaxN = 1 << 20;
    private const int MaxR = 16;
    private const int MaxP = 4;
    // The largest N and r together would need 2 GiB, more than one array can hold.
    private const long MaxScryptMemory = 1L << 30;

    private sealed record Envelope(string App, int Version, string Kdf, byte[] Salt, int N, int R, int P, string Token)
    {
        public bool IsWellFormed =>
            App == VaultFile.AppName
            && Version == LegacyVault.Version
            && Kdf == "scrypt"
            && Salt is { Length: SaltSize }
            && N is > 1 and <= MaxN && int.IsPow2(N)
            && R is >= 1 and <= MaxR
            && P is >= 1 and <= MaxP
            && 128L * N * R <= MaxScryptMemory
            && Token is not null;
    }

    private sealed record Payload(int Version, List<LegacyAccount> Accounts);

    private sealed record LegacyAccount(
        Guid Id,
        string? Label,
        [property: JsonConverter(typeof(SecretConverter))] byte[]? Secret,
        DateTime CreatedUtc);

    // Accounts come back in the order the old app displayed them. The caller zeroes their secrets.
    public static IReadOnlyList<Account> Open(ReadOnlySpan<byte> bytes, string password)
    {
        var envelope = ParseEnvelope(bytes);
        var key = Scrypt.DeriveKey(password, envelope.Salt, envelope.N, envelope.R, envelope.P);
        byte[] json = [];
        try
        {
            if (!Fernet.TryDecrypt(key, envelope.Token, out json)) throw new WrongPasswordException();
            return ReadAccounts(json);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or JsonException)
        {
            throw new VaultCorruptException(VaultFile.DamagedMessage, ex);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(json);
        }
    }

    private static Envelope ParseEnvelope(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return JsonSerializer.Deserialize<Envelope>(bytes) is { IsWellFormed: true } envelope
                ? envelope
                : throw new VaultCorruptException(VaultFile.DamagedMessage);
        }
        catch (JsonException ex)
        {
            throw new VaultCorruptException(VaultFile.DamagedMessage, ex);
        }
    }

    private static List<Account> ReadAccounts(ReadOnlySpan<byte> json)
    {
        if (JsonSerializer.Deserialize<Payload>(json) is not { Version: LegacyVault.Version, Accounts: { } stored } || stored.Contains(null!))
            throw new VaultCorruptException(VaultFile.DamagedMessage);

        if (stored.Find(account => account.Secret is not { Length: > 0 }) is { } unreadable)
        {
            foreach (var account in stored) CryptographicOperations.ZeroMemory(account.Secret);
            throw new VaultCorruptException($"The secret key for \"{unreadable.Label}\" can't be read. Nothing was changed.");
        }

        var ids = new HashSet<Guid>();
        var accounts = new List<Account>();
        foreach (var account in stored.OrderBy(account => account.Label, StringComparer.OrdinalIgnoreCase))
        {
            var id = account.Id;
            while (id == Guid.Empty || !ids.Add(id)) id = Guid.NewGuid();
            var (issuer, name) = SplitLabel(account.Label ?? "");
            accounts.Add(new Account { Id = id, Issuer = issuer, Name = name, Secret = account.Secret!, CreatedUtc = account.CreatedUtc });
        }

        return accounts;
    }

    private static (string Issuer, string Name) SplitLabel(string label)
    {
        var colon = label.IndexOf(':');
        if (colon < 0) return ("", label);
        var issuer = label[..colon].Trim();
        var name = label[(colon + 1)..].Trim();
        return issuer.Length > 0 && name.Length > 0 ? (issuer, name) : ("", label);
    }

    // Decodes from the JSON buffer straight to bytes, so the secret never becomes a string. Empty when it isn't Base32.
    private sealed class SecretConverter : JsonConverter<byte[]>
    {
        public override byte[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String) throw new JsonException();
            var text = new byte[reader.ValueSpan.Length];
            try
            {
                return DecodeBase32(text.AsSpan(0, reader.CopyString(text)));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(text);
            }
        }

        public override void Write(Utf8JsonWriter writer, byte[] value, JsonSerializerOptions options) => throw new NotSupportedException();
    }

    // Accepts exactly what the old app accepted: any case, spaces, dashes and trailing '='.
    private static byte[] DecodeBase32(ReadOnlySpan<byte> text)
    {
        text = text.Trim(" \t\r\n"u8).TrimEnd("= -"u8);
        var buffer = new byte[text.Length * 5 / 8];
        try
        {
            var count = 0;
            var bits = 0;
            var bitCount = 0;
            foreach (var c in text)
            {
                if (c is (byte)' ' or (byte)'-') continue;
                var value = c switch
                {
                    >= (byte)'A' and <= (byte)'Z' => c - 'A',
                    >= (byte)'a' and <= (byte)'z' => c - 'a',
                    >= (byte)'2' and <= (byte)'7' => c - '2' + 26,
                    _ => -1
                };
                if (value < 0) return [];

                bits = (bits << 5) | value;
                bitCount += 5;
                if (bitCount >= 8)
                {
                    bitCount -= 8;
                    buffer[count++] = (byte)(bits >> bitCount);
                }
            }

            return buffer[..count];
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }
}
