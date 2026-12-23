using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using NSec.Cryptography;

namespace ApexAuth.Core.Vault;

internal readonly record struct KdfCost(int MemoryKiB, int Passes)
{
    // libsodium's Argon2id has a single lane and needs at least 8 KiB.
    public const int Lanes = 1;
    public const int MinMemoryKiB = 8;
    public const int MaxMemoryKiB = 1024 * 1024;
    public const int MaxPasses = 16;

    public static KdfCost Default { get; } = new(256 * 1024, 4);
}

internal static class VaultCrypto
{
    public const int KeySize = 32;
    public const int NonceSize = 24;
    public const int TagSize = 16;
    public const int WrappedKeySize = KeySize + TagSize;
    public const int SaltSize = 16;
    public const int ChallengeSize = 32;

    private static readonly AeadAlgorithm Aead = AeadAlgorithm.XChaCha20Poly1305;
    private static readonly KeyDerivationAlgorithm Hkdf = KeyDerivationAlgorithm.HkdfSha256;

    // Exportable so that a slot added later can wrap it. The key itself stays in libsodium's guarded memory.
    private static KeyCreationParameters Exportable => new() { ExportPolicy = KeyExportPolicies.AllowPlaintextExport };

    public static Key NewDataKey() => Key.Create(Aead, Exportable);

    public static PasswordSlot WrapWithPassword(Key dataKey, string password, KdfCost cost)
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

    public static HelloSlot WrapWithSignature(Key dataKey, ReadOnlySpan<byte> challenge, ReadOnlySpan<byte> signature)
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

    public static Key Unwrap(PasswordSlot slot, string password)
    {
        using var wrappingKey = DeriveWrappingKey(slot, password);
        return Unwrap(slot.WrappedKey, wrappingKey, slot.Nonce, AssociatedData(slot));
    }

    public static Key Unwrap(HelloSlot slot, ReadOnlySpan<byte> signature)
    {
        // HKDF refuses empty input.
        if (signature.IsEmpty) throw new WrongPasswordException();
        using var wrappingKey = DeriveWrappingKey(slot, signature);
        return Unwrap(slot.WrappedKey, wrappingKey, slot.Nonce, AssociatedData(slot));
    }

    public static SealedPayload Seal(Key dataKey, ReadOnlySpan<byte> plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        return new SealedPayload { Nonce = nonce, Ciphertext = Aead.Encrypt(dataKey, nonce, PayloadAssociatedData(), plaintext) };
    }

    // Null when the payload was altered or belongs to another key. The caller zeroes the result.
    public static byte[]? Open(Key dataKey, SealedPayload payload) =>
        Aead.Decrypt(dataKey, payload.Nonce, PayloadAssociatedData(), payload.Ciphertext);

    public static byte[] AssociatedData(PasswordSlot slot) => Encode(
        Text(VaultFile.AppName), Text("key slot"), Number(VaultFile.CurrentVersion), Text("password"),
        Text(slot.Kdf), Number(slot.MemoryKiB), Number(slot.Passes), Number(slot.Lanes), slot.Salt);

    public static byte[] AssociatedData(HelloSlot slot) => Encode(
        Text(VaultFile.AppName), Text("key slot"), Number(VaultFile.CurrentVersion), Text("hello"),
        Text(slot.Kdf), slot.Challenge);

    public static byte[] PayloadAssociatedData() => Encode(
        Text(VaultFile.AppName), Text("payload"), Number(VaultFile.CurrentVersion));

    private static Key DeriveWrappingKey(PasswordSlot slot, string password)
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
            return Hkdf.DeriveKey(derived, [], "ApexAuth v2 password slot"u8, Aead);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
            CryptographicOperations.ZeroMemory(derived);
        }
    }

    private static Key DeriveWrappingKey(HelloSlot slot, ReadOnlySpan<byte> signature) =>
        Hkdf.DeriveKey(signature, slot.Challenge, "ApexAuth v2 hello slot"u8, Aead);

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

    // A slot that doesn't authenticate can't be told apart from a wrong password.
    private static Key Unwrap(byte[] wrappedKey, Key wrappingKey, byte[] nonce, byte[] associatedData)
    {
        Span<byte> raw = stackalloc byte[KeySize];
        try
        {
            return Aead.Decrypt(wrappingKey, nonce, associatedData, wrappedKey, raw)
                ? Key.Import(Aead, raw, KeyBlobFormat.RawSymmetricKey, Exportable)
                : throw new WrongPasswordException();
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
