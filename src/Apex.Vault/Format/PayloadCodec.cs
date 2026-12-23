using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Apex.Vault;

internal static class PayloadFormat
{
    // Version 2 added the recovery key.
    public const int CurrentVersion = 2;
    public const int BlockSize = 1024;
}

// The plaintext inside the payload: versioned JSON, padded with spaces so its size doesn't reveal the number of items.
internal sealed class PayloadCodec<T> where T : class
{
    private readonly string _app;
    private readonly VaultItems<T> _items;
    private readonly JsonSerializerOptions _json;

    public PayloadCodec(string app, VaultItems<T> items)
    {
        (_app, _items) = (app, items);
        _json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { NameList } }
        };

        void NameList(JsonTypeInfo type)
        {
            if (type.Type != typeof(Payload)) return;
            type.Properties.Single(property => property.PropertyType == typeof(IReadOnlyList<T>)).Name = items.ListName;
        }
    }

    private sealed record Payload
    {
        public required int Version { get; init; }
        // The public half of the recovery phrase's key.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public byte[]? RecoveryKey { get; init; }
        public required IReadOnlyList<T> Items { get; init; }
    }

    // The caller zeroes the result.
    public byte[] Encode(IReadOnlyList<T> items, byte[]? recoveryKey = null)
    {
        foreach (var item in items) _items.Validate(item);

        var json = JsonSerializer.SerializeToUtf8Bytes(new Payload { Version = PayloadFormat.CurrentVersion, RecoveryKey = recoveryKey, Items = items }, _json);
        try
        {
            var padded = new byte[(json.Length + PayloadFormat.BlockSize - 1) / PayloadFormat.BlockSize * PayloadFormat.BlockSize];
            json.CopyTo(padded, 0);
            padded.AsSpan(json.Length).Fill((byte)' ');
            return padded;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(json);
        }
    }

    public IReadOnlyList<T> Decode(ReadOnlyMemory<byte> plaintext, out byte[]? recoveryKey)
    {
        try
        {
            // The version comes first: a newer payload may not fit this build's model.
            using (var document = JsonDocument.Parse(plaintext))
            {
                if (document.RootElement.GetProperty("version").GetInt32() > PayloadFormat.CurrentVersion) throw VaultCorruptException.TooNew(_app);
            }

            if (JsonSerializer.Deserialize<Payload>(plaintext.Span, _json) is not { Version: >= 1 and <= PayloadFormat.CurrentVersion, Items: { } items } payload
                || payload is { Version: 1, RecoveryKey: not null }
                || items.Contains(null!))
            {
                throw VaultCorruptException.Damaged(_app);
            }

            foreach (var item in items) _items.Validate(item);
            recoveryKey = payload.RecoveryKey;
            return items;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
        {
            throw VaultCorruptException.Damaged(_app, ex);
        }
    }
}
