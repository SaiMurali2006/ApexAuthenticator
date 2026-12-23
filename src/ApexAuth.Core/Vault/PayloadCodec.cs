using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;

namespace ApexAuth.Core.Vault;

// The plaintext inside the payload: versioned JSON, padded with spaces so its size doesn't reveal the account count.
internal static class PayloadCodec
{
    // Version 2 added the recovery key.
    public const int CurrentVersion = 2;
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
        // The public half of the recovery phrase's key.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public byte[]? RecoveryKey { get; init; }
        public required IReadOnlyList<Account> Accounts { get; init; }
    }

    // The caller zeroes the result.
    public static byte[] Encode(IReadOnlyList<Account> accounts, byte[]? recoveryKey = null)
    {
        foreach (var account in accounts) Validate(account);

        var json = JsonSerializer.SerializeToUtf8Bytes(new Payload { Version = CurrentVersion, RecoveryKey = recoveryKey, Accounts = accounts }, Json);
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

    public static IReadOnlyList<Account> Decode(ReadOnlyMemory<byte> plaintext, out byte[]? recoveryKey)
    {
        try
        {
            // The version comes first: a newer payload may not fit this build's model.
            using (var document = JsonDocument.Parse(plaintext))
            {
                if (document.RootElement.GetProperty("version").GetInt32() > CurrentVersion)
                    throw new VaultCorruptException(VaultFile.NewerMessage);
            }

            if (JsonSerializer.Deserialize<Payload>(plaintext.Span, Json) is not { Version: >= 1 and <= CurrentVersion, Accounts: { } accounts } payload
                || payload is { Version: 1, RecoveryKey: not null })
            {
                throw new VaultCorruptException(VaultFile.DamagedMessage);
            }

            foreach (var account in accounts) Validate(account);
            recoveryKey = payload.RecoveryKey;
            return accounts;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
        {
            throw new VaultCorruptException(VaultFile.DamagedMessage, ex);
        }
    }

    // Runs on the way in and on the way out, so a vault that was saved can always be opened again.
    // Anything accepted here must also produce a code: an account that can't would lock the user out of all the others.
    public static void Validate(Account? account)
    {
        if (account is not { Issuer: not null, Name: not null, Secret.Length: > 0, Counter: >= 0 }
            || account.Digits is < OtpGenerator.MinDigits or > OtpGenerator.MaxDigits
            || account.Period is < OtpGenerator.MinPeriod or > OtpGenerator.MaxPeriod
            || !Enum.IsDefined(account.Type)
            || !Enum.IsDefined(account.Algorithm))
        {
            throw new ArgumentException("The account has missing or unsupported settings.");
        }
    }
}
