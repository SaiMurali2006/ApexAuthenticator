using System.Collections.ObjectModel;
using System.Security.Cryptography;
using NSec.Cryptography;

namespace Apex.Vault;

// Everything that exists only while the vault is open. Owns the data key and every secret array it is given.
internal sealed class VaultSession<T> : IDisposable where T : class
{
    private readonly VaultItems<T> _kind;
    // Also holds the secrets of removed and edited items, which a caller may still be using (to undo a removal, say).
    private readonly HashSet<byte[]> _secrets = [];

    public VaultSession(VaultItems<T> kind, Key dataKey, VaultFile file, IReadOnlyList<T> items)
    {
        _kind = kind;
        DataKey = dataKey;
        File = file;
        Items = Own(items);
    }

    public Key DataKey { get; private set; }
    // As last read or written.
    public VaultFile File { get; private set; }
    public ReadOnlyCollection<T> Items { get; private set; }

    public void Adopt(Key dataKey, VaultFile file, IReadOnlyList<T> items)
    {
        if (!ReferenceEquals(DataKey, dataKey)) DataKey.Dispose();
        DataKey = dataKey;
        File = file;
        Items = Own(items);
    }

    public void Dispose()
    {
        foreach (var secret in _secrets) CryptographicOperations.ZeroMemory(secret);
        // An item's arrays may have been swapped since the last save.
        foreach (var secret in Items.SelectMany(_kind.SecretsOf)) CryptographicOperations.ZeroMemory(secret);
        DataKey.Dispose();
    }

    private ReadOnlyCollection<T> Own(IReadOnlyList<T> items)
    {
        foreach (var secret in items.SelectMany(_kind.SecretsOf)) _secrets.Add(secret);
        return items.ToList().AsReadOnly();
    }
}
