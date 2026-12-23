using System.Text.Json.Serialization;

namespace Apex.Vault;

// The JSON envelope on disk. Nothing in it is trusted until its ciphertexts authenticate.
internal sealed record VaultFile
{
    public required string App { get; init; }
    public required int Version { get; init; }
    public required KeySlots Slots { get; init; }
    public required SealedPayload Payload { get; init; }

    [JsonIgnore]
    public bool IsWellFormed =>
        Slots is { Password.IsWellFormed: true, Hello: null or { IsWellFormed: true }, Recovery: null or { IsWellFormed: true } }
        && Payload is { IsWellFormed: true };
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
        && Challenge is { Length: QuickUnlock.ChallengeSize }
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
        && (Ciphertext.Length - VaultCrypto.TagSize) % PayloadFormat.BlockSize == 0;
}
