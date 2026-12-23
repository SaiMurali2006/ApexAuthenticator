using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using NSec.Cryptography;

namespace Apex.Vault;

internal readonly record struct KdfCost(int MemoryKiB, int Passes)
{
    // libsodium's Argon2id has a single lane and needs at least 8 KiB.
    public const int Lanes = 1;
    public const int MinMemoryKiB = 8;
    public const int MaxMemoryKiB = 1024 * 1024;
    public const int MaxPasses = 16;

    public static KdfCost Default { get; } = new(256 * 1024, 4);
}

// All cryptography of the vault. `app` is part of every derived key and of all associated data, so no app can open another app's files.
internal sealed class VaultCrypto(string app)
{
    public const int KeySize = 32;
    public const int NonceSize = 24;
    public const int TagSize = 16;
    public const int WrappedKeySize = KeySize + TagSize;
    public const int SaltSize = 16;

    // Password and hello slots move unchanged from version 2 files into newer ones, because only the user's password or signature can remake them.
    private const int UnlockSlotVersion = 2;
    private const int RecoverySlotVersion = 3;

    private static readonly AeadAlgorithm Aead = AeadAlgorithm.XChaCha20Poly1305;
    private static readonly KeyAgreementAlgorithm Agreement = KeyAgreementAlgorithm.X25519;
    private static readonly KeyDerivationAlgorithm Hkdf = KeyDerivationAlgorithm.HkdfSha256;

    // Exportable so that a slot added later can wrap it. The key itself stays in libsodium's guarded memory.
    private static KeyCreationParameters Exportable => new() { ExportPolicy = KeyExportPolicies.AllowPlaintextExport };

    public static Key NewDataKey() => Key.Create(Aead, Exportable);

    public PasswordSlot WrapWithPassword(Key dataKey, string password, KdfCost cost)
    {
        var slot = new PasswordSlot
        {
            Kdf = PasswordSlot.Algorithm,
            MemoryKiB = cost.MemoryKiB,
            Passes = cost.Passes,
            Lanes = KdfCost.Lanes,
            Salt = RandomNumberGenerator.GetBytes(SaltSize),
            Nonce = RandomNumberGenerator.GetBytes(NonceSize),
            WrappedKey = []
        };
        using var wrappingKey = DeriveWrappingKey(slot, password);
        return slot with { WrappedKey = Wrap(dataKey, wrappingKey, slot.Nonce, AssociatedData(slot)) };
    }

    public HelloSlot WrapWithSignature(Key dataKey, ReadOnlySpan<byte> challenge, ReadOnlySpan<byte> signature)
    {
        var slot = new HelloSlot
        {
            Kdf = HelloSlot.Algorithm,
            Challenge = challenge.ToArray(),
            Nonce = RandomNumberGenerator.GetBytes(NonceSize),
            WrappedKey = []
        };
        using var wrappingKey = DeriveWrappingKey(slot, signature);
        return slot with { WrappedKey = Wrap(dataKey, wrappingKey, slot.Nonce, AssociatedData(slot)) };
    }

    public byte[] RecoveryPublicKey(RecoveryPhrase phrase)
    {
        using var key = DeriveRecoveryKey(phrase);
        return key.PublicKey.Export(KeyBlobFormat.RawPublicKey);
    }

    // Needs only the public half, so a new data key can be wrapped while the phrase itself is on paper.
    public RecoverySlot WrapForRecovery(Key dataKey, byte[] publicKey)
    {
        using var ephemeral = Key.Create(Agreement);
        var slot = new RecoverySlot
        {
            Kdf = RecoverySlot.Algorithm,
            PublicKey = publicKey,
            EphemeralKey = ephemeral.PublicKey.Export(KeyBlobFormat.RawPublicKey),
            Nonce = RandomNumberGenerator.GetBytes(NonceSize),
            WrappedKey = []
        };
        using var wrappingKey = DeriveWrappingKey(slot, ephemeral, publicKey) ?? throw new CryptographicException("The recovery key can't be used.");
        return slot with { WrappedKey = Wrap(dataKey, wrappingKey, slot.Nonce, AssociatedData(slot)) };
    }

    public Key Unwrap(PasswordSlot slot, string password)
    {
        using var wrappingKey = DeriveWrappingKey(slot, password);
        return Unwrap(slot.WrappedKey, wrappingKey, slot.Nonce, AssociatedData(slot)) ?? throw new WrongPasswordException();
    }

    public Key Unwrap(HelloSlot slot, ReadOnlySpan<byte> signature)
    {
        // HKDF refuses empty input.
        if (signature.IsEmpty) throw new WrongPasswordException();
        using var wrappingKey = DeriveWrappingKey(slot, signature);
        return Unwrap(slot.WrappedKey, wrappingKey, slot.Nonce, AssociatedData(slot)) ?? throw new WrongPasswordException();
    }

    public Key Unwrap(RecoverySlot slot, RecoveryPhrase phrase)
    {
        using var recoveryKey = DeriveRecoveryKey(phrase);
        using var wrappingKey = DeriveWrappingKey(slot, recoveryKey, slot.EphemeralKey) ?? throw new WrongRecoveryPhraseException();
        return Unwrap(slot.WrappedKey, wrappingKey, slot.Nonce, AssociatedData(slot)) ?? throw new WrongRecoveryPhraseException();
    }

    public SealedPayload Seal(Key dataKey, ReadOnlySpan<byte> plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        return new SealedPayload { Nonce = nonce, Ciphertext = Aead.Encrypt(dataKey, nonce, PayloadAssociatedData(VaultFormat.CurrentVersion), plaintext) };
    }

    // Null when the payload was altered or belongs to another key or file version. The caller zeroes the result.
    public byte[]? Open(Key dataKey, SealedPayload payload, int fileVersion) =>
        Aead.Decrypt(dataKey, payload.Nonce, PayloadAssociatedData(fileVersion), payload.Ciphertext);

    public byte[] AssociatedData(PasswordSlot slot) => Encode(
        Text(app), Text("key slot"), Number(UnlockSlotVersion), Text("password"),
        Text(slot.Kdf), Number(slot.MemoryKiB), Number(slot.Passes), Number(slot.Lanes), slot.Salt);

    public byte[] AssociatedData(HelloSlot slot) => Encode(
        Text(app), Text("key slot"), Number(UnlockSlotVersion), Text("hello"),
        Text(slot.Kdf), slot.Challenge);

    public byte[] AssociatedData(RecoverySlot slot) => Encode(
        Text(app), Text("key slot"), Number(RecoverySlotVersion), Text("recovery"),
        Text(slot.Kdf), slot.PublicKey, slot.EphemeralKey);

    public byte[] PayloadAssociatedData(int fileVersion) => Encode(
        Text(app), Text("payload"), Number(fileVersion));

    private Key DeriveWrappingKey(PasswordSlot slot, string password)
    {
        var argon2 = PasswordBasedKeyDerivationAlgorithm.Argon2id(new Argon2Parameters
        {
            MemorySize = slot.MemoryKiB,
            NumberOfPasses = slot.Passes,
            DegreeOfParallelism = slot.Lanes
        });
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        Span<byte> derived = stackalloc byte[KeySize];
        try
        {
            argon2.DeriveBytes(passwordBytes, slot.Salt, derived);
            return Hkdf.DeriveKey(derived, [], Text($"{app} v2 password slot"), Aead);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
            CryptographicOperations.ZeroMemory(derived);
        }
    }

    private Key DeriveWrappingKey(HelloSlot slot, ReadOnlySpan<byte> signature) =>
        Hkdf.DeriveKey(signature, slot.Challenge, Text($"{app} v2 hello slot"), Aead);

    // Null when `theirs` is not a usable public key.
    private Key? DeriveWrappingKey(RecoverySlot slot, Key mine, byte[] theirs)
    {
        if (!PublicKey.TryImport(Agreement, theirs, KeyBlobFormat.RawPublicKey, out var publicKey) || publicKey is null) return null;
        using var shared = Agreement.Agree(mine, publicKey);
        return shared is null ? null : Hkdf.DeriveKey(shared, [.. slot.EphemeralKey, .. slot.PublicKey], Text($"{app} v3 recovery slot"), Aead);
    }

    // The phrase is 128 random bits, so it needs no slow hash.
    private Key DeriveRecoveryKey(RecoveryPhrase phrase)
    {
        var entropy = phrase.CopyEntropy();
        try
        {
            return Hkdf.DeriveKey(entropy, [], Text($"{app} v3 recovery phrase"), Agreement);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(entropy);
        }
    }

    private static byte[] Wrap(Key dataKey, Key wrappingKey, byte[] nonce, byte[] associatedData)
    {
        var raw = dataKey.Export(KeyBlobFormat.RawSymmetricKey);
        try
        {
            return Aead.Encrypt(wrappingKey, nonce, associatedData, raw);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(raw);
        }
    }

    // Null when the slot doesn't authenticate, which can't be told apart from a wrong password.
    private static Key? Unwrap(byte[] wrappedKey, Key wrappingKey, byte[] nonce, byte[] associatedData)
    {
        Span<byte> raw = stackalloc byte[KeySize];
        try
        {
            return Aead.Decrypt(wrappingKey, nonce, associatedData, wrappedKey, raw)
                ? Key.Import(Aead, raw, KeyBlobFormat.RawSymmetricKey, Exportable)
                : null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(raw);
        }
    }

    // Every field is length-prefixed, so two different field lists never encode to the same bytes.
    private static byte[] Encode(params byte[][] fields)
    {
        var buffer = new ArrayBufferWriter<byte>();
        foreach (var field in fields)
        {
            buffer.Write(Number(field.Length));
            buffer.Write(field);
        }

        return buffer.WrittenSpan.ToArray();
    }

    private static byte[] Text(string value) => Encoding.UTF8.GetBytes(value);

    private static byte[] Number(int value)
    {
        var bytes = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        return bytes;
    }
}
