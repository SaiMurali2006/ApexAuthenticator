using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NSec.Cryptography;

namespace Apex.Vault;

internal static class VaultFormat
{
    // Version 3 added the recovery slot. Version 2 files still open, and are written as version 3 on their next save.
    // Version 1 belongs to the app, see VaultItems.OpenVersion1.
    public const int CurrentVersion = 3;
    public const int OldestVersion = 2;
    public const int AppOwnedVersion = 1;
    public const int MaxFileSize = 16 * 1024 * 1024;

    // Unknown members are refused: ignoring them would silently drop them on the next save.
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    public static byte[] Serialize(VaultFile file)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(file, Json);
        return bytes.Length <= MaxFileSize ? bytes : throw new IOException("Your vault is full. Shorten long notes or delete something, then try again.");
    }
}

// Turns the bytes of one app's vault files into items and back.
internal sealed class VaultFormat<T>(string app, VaultItems<T> items) where T : class
{
    public string App => app;
    public VaultCrypto Crypto { get; } = new(app);
    public PayloadCodec<T> Payload { get; } = new(app, items);

    public byte[] Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > VaultFormat.MaxFileSize) throw VaultCorruptException.Damaged(app);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    // Returns a version this build can open, or throws.
    public int ReadVersion(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && (root.TryGetProperty("version", out var property) || root.TryGetProperty("Version", out property))
                && property.ValueKind == JsonValueKind.Number
                && property.TryGetInt32(out var version)
                && version >= VaultFormat.AppOwnedVersion)
            {
                return version <= VaultFormat.CurrentVersion ? version : throw VaultCorruptException.TooNew(app);
            }
        }
        // A property name with a broken escape throws InvalidOperationException.
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw VaultCorruptException.Damaged(app, ex);
        }

        throw VaultCorruptException.Damaged(app);
    }

    public VaultFile Parse(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return JsonSerializer.Deserialize<VaultFile>(bytes, VaultFormat.Json) is
                { IsWellFormed: true, Version: >= VaultFormat.OldestVersion and <= VaultFormat.CurrentVersion } file && file.App == app
                ? file
                : throw VaultCorruptException.Damaged(app);
        }
        catch (JsonException ex)
        {
            throw VaultCorruptException.Damaged(app, ex);
        }
    }

    public VaultFile Seal(Key dataKey, KeySlots slots, IReadOnlyList<T> contents)
    {
        var plaintext = Payload.Encode(contents, slots.Recovery?.PublicKey);
        try
        {
            return new VaultFile { App = app, Version = VaultFormat.CurrentVersion, Slots = slots, Payload = Crypto.Seal(dataKey, plaintext) };
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public IReadOnlyList<T> OpenPayload(VaultFile file, Key dataKey)
    {
        var plaintext = Crypto.Open(dataKey, file.Payload, file.Version) ?? throw VaultCorruptException.Damaged(app);
        try
        {
            var contents = Payload.Decode(plaintext, out var recoveryKey);
            // Later data keys are wrapped for the key in the slot, so one that someone wrote into the file must never be trusted.
            if (!recoveryKey.AsSpan().SequenceEqual(file.Slots.Recovery?.PublicKey))
            {
                foreach (var secret in contents.SelectMany(items.SecretsOf)) CryptographicOperations.ZeroMemory(secret);
                throw VaultCorruptException.Damaged(app);
            }

            return contents;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }
}
