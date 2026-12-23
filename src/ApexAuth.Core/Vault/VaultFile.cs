using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using ApexAuth.Core.Legacy;
using ApexAuth.Core.Models;
using NSec.Cryptography;

namespace ApexAuth.Core.Vault;

// The JSON envelope on disk. Nothing in it is trusted until its ciphertexts authenticate.
internal sealed record VaultFile
{
    public const string AppName = "ApexAuth";
    // Version 3 added the recovery slot. Version 2 files still open, and are written as version 3 on their next save.
    public const int CurrentVersion = 3;
    private const int OldestVersion = 2;
    public const int MaxFileSize = 16 * 1024 * 1024;
    public const string DamagedMessage = "This file is damaged or isn't an ApexAuth vault.";
    public const string NewerMessage = "This vault was made by a newer version of ApexAuth. Update the app to open it.";

    // Unknown members are refused: ignoring them would silently drop them on the next save.
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    public required string App { get; init; }
    public required int Version { get; init; }
    public required KeySlots Slots { get; init; }
    public required SealedPayload Payload { get; init; }

    public static byte[] Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > MaxFileSize) throw new VaultCorruptException(DamagedMessage);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    // Returns a version this build can open, or throws.
    public static int ReadVersion(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && (root.TryGetProperty("version", out var property) || root.TryGetProperty("Version", out property))
                && property.ValueKind == JsonValueKind.Number
                && property.TryGetInt32(out var version)
                && version >= LegacyVault.Version)
            {
                return version <= CurrentVersion ? version : throw new VaultCorruptException(NewerMessage);
            }
        }
        // A property name with a broken escape throws InvalidOperationException.
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new VaultCorruptException(DamagedMessage, ex);
        }

        throw new VaultCorruptException(DamagedMessage);
    }

    public static VaultFile Parse(ReadOnlySpan<byte> bytes)
    {
        VaultFile? file;
        try
        {
            file = JsonSerializer.Deserialize<VaultFile>(bytes, Json);
        }
        catch (JsonException ex)
        {
            throw new VaultCorruptException(DamagedMessage, ex);
        }

        if (file is not { App: AppName, Version: >= OldestVersion and <= CurrentVersion, Slots.Password.IsWellFormed: true, Payload.IsWellFormed: true }
            || file.Slots.Hello is { IsWellFormed: false }
            || file.Slots.Recovery is { IsWellFormed: false })
        {
            throw new VaultCorruptException(DamagedMessage);
        }

        return file;
    }

    public static VaultFile Seal(Key dataKey, KeySlots slots, IReadOnlyList<Account> accounts)
    {
        var plaintext = PayloadCodec.Encode(accounts, slots.Recovery?.PublicKey);
        try
        {
            return new VaultFile { App = AppName, Version = CurrentVersion, Slots = slots, Payload = VaultCrypto.Seal(dataKey, plaintext) };
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public IReadOnlyList<Account> OpenPayload(Key dataKey)
    {
        var plaintext = VaultCrypto.Open(dataKey, Payload, Version) ?? throw new VaultCorruptException(DamagedMessage);
        try
        {
            var accounts = PayloadCodec.Decode(plaintext, out var recoveryKey);
            // Later data keys are wrapped for the key in the slot, so one that someone wrote into the file must never be trusted.
            if (!recoveryKey.AsSpan().SequenceEqual(Slots.Recovery?.PublicKey))
            {
                foreach (var account in accounts) CryptographicOperations.ZeroMemory(account.Secret);
                throw new VaultCorruptException(DamagedMessage);
            }

            return accounts;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public byte[] Serialize()
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(this, Json);
        return bytes.Length <= MaxFileSize ? bytes : throw new InvalidOperationException("The vault is too large to save.");
    }
}

internal sealed record KeySlots
{
    public required PasswordSlot Password { get; init; }
    public HelloSlot? Hello { get; init; }
    public RecoverySlot? Recovery { get; init; }
}

internal sealed record PasswordSlot
{
    public const string Algorithm = "argon2id";

    public required string Kdf { get; init; }
    public required int MemoryKiB { get; init; }
    public required int Passes { get; init; }
    public required int Lanes { get; init; }
    public required byte[] Salt { get; init; }
    public required byte[] Nonce { get; init; }
    public required byte[] WrappedKey { get; init; }

    // Checked before the KDF runs: a hostile file must not be able to demand unbounded memory or time.
    [JsonIgnore]
    public bool IsWellFormed =>
        Kdf == Algorithm
        && MemoryKiB is >= KdfCost.MinMemoryKiB and <= KdfCost.MaxMemoryKiB
        && Passes is >= 1 and <= KdfCost.MaxPasses
        && Lanes == KdfCost.Lanes
        && Salt is { Length: VaultCrypto.SaltSize }
        && Nonce is { Length: VaultCrypto.NonceSize }
        && WrappedKey is { Length: VaultCrypto.WrappedKeySize };
}

internal sealed record HelloSlot
{
    public const string Algorithm = "hkdf-sha256";

    public required string Kdf { get; init; }
    public required byte[] Challenge { get; init; }
    public required byte[] Nonce { get; init; }
    public required byte[] WrappedKey { get; init; }

    [JsonIgnore]
    public bool IsWellFormed =>
        Kdf == Algorithm
        && Challenge is { Length: VaultCrypto.ChallengeSize }
        && Nonce is { Length: VaultCrypto.NonceSize }
        && WrappedKey is { Length: VaultCrypto.WrappedKeySize };
}

internal sealed record RecoverySlot
{
    public const string Algorithm = "x25519-hkdf-sha256";

    public required string Kdf { get; init; }
    public required byte[] PublicKey { get; init; }
    public required byte[] EphemeralKey { get; init; }
    public required byte[] Nonce { get; init; }
    public required byte[] WrappedKey { get; init; }

    [JsonIgnore]
    public bool IsWellFormed =>
        Kdf == Algorithm
        && PublicKey is { Length: VaultCrypto.KeySize }
        && EphemeralKey is { Length: VaultCrypto.KeySize }
        && Nonce is { Length: VaultCrypto.NonceSize }
        && WrappedKey is { Length: VaultCrypto.WrappedKeySize };
}

internal sealed record SealedPayload
{
    public required byte[] Nonce { get; init; }
    public required byte[] Ciphertext { get; init; }

    [JsonIgnore]
    public bool IsWellFormed =>
        Nonce is { Length: VaultCrypto.NonceSize }
        && Ciphertext is { Length: > VaultCrypto.TagSize }
        && (Ciphertext.Length - VaultCrypto.TagSize) % PayloadCodec.BlockSize == 0;
}
