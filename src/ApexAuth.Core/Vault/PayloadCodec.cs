using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using ApexAuth.Core.Models;

namespace ApexAuth.Core.Vault;

// The plaintext inside the payload: versioned JSON, padded with spaces so its size doesn't reveal the account count.
internal static class PayloadCodec
{
    public const int CurrentVersion = 1;
    public const int BlockSize = 1024;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    private sealed record Payload
    {
        public required int Version { get; init; }
        public required IReadOnlyList<Account> Accounts { get; init; }
    }

    // The caller zeroes the result.
    public static byte[] Encode(IReadOnlyList<Account> accounts)
    {
        foreach (var account in accounts) Validate(account);

        var json = JsonSerializer.SerializeToUtf8Bytes(new Payload { Version = CurrentVersion, Accounts = accounts }, Json);
        try
        {
            var padded = new byte[(json.Length + BlockSize - 1) / BlockSize * BlockSize];
            json.CopyTo(padded, 0);
            padded.AsSpan(json.Length).Fill((byte)' ');
            return padded;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(json);
        }
    }

    public static IReadOnlyList<Account> Decode(ReadOnlyMemory<byte> plaintext)
    {
        try
        {
            // The version comes first: a newer payload may not fit this build's model.
            using (var document = JsonDocument.Parse(plaintext))
            {
                if (document.RootElement.GetProperty("version").GetInt32() > CurrentVersion)
                    throw new VaultCorruptException(VaultFile.NewerMessage);
            }

            if (JsonSerializer.Deserialize<Payload>(plaintext.Span, Json) is not { Version: CurrentVersion, Accounts: { } accounts })
                throw new VaultCorruptException(VaultFile.DamagedMessage);

            foreach (var account in accounts) Validate(account);
            return accounts;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
        {
            throw new VaultCorruptException(VaultFile.DamagedMessage, ex);
        }
    }

    // Runs on the way in and on the way out, so a vault that was saved can always be opened again.
    public static void Validate(Account? account)
    {
        if (account is not { Issuer: not null, Name: not null, Secret.Length: > 0, Digits: >= 6 and <= 8, Period: > 0, Counter: >= 0 }
            || !Enum.IsDefined(account.Type)
            || !Enum.IsDefined(account.Algorithm))
        {
            throw new ArgumentException("The account has missing or unsupported settings.");
        }
    }
}
