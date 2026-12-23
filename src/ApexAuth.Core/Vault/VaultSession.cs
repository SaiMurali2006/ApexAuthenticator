using System.Collections.ObjectModel;
using System.Security.Cryptography;
using ApexAuth.Core.Models;
using NSec.Cryptography;

namespace ApexAuth.Core.Vault;

// Everything that exists only while the vault is open. Owns the data key and every secret array it is given.
internal sealed class VaultSession : IDisposable
{
    // Also holds the secrets of removed and edited accounts, which a caller may still be using (to undo a removal, say).
    private readonly HashSet<byte[]> _secrets = [];

    public VaultSession(Key dataKey, VaultFile file, IReadOnlyList<Account> accounts)
    {
        DataKey = dataKey;
        File = file;
        Accounts = Own(accounts);
    }

    public Key DataKey { get; private set; }
    // As last read or written.
    public VaultFile File { get; private set; }
    public ReadOnlyCollection<Account> Accounts { get; private set; }

    public void Adopt(Key dataKey, VaultFile file, IReadOnlyList<Account> accounts)
    {
        if (!ReferenceEquals(DataKey, dataKey)) DataKey.Dispose();
        DataKey = dataKey;
        File = file;
        Accounts = Own(accounts);
    }

    public void Dispose()
    {
        foreach (var secret in _secrets) CryptographicOperations.ZeroMemory(secret);
        foreach (var account in Accounts) CryptographicOperations.ZeroMemory(account.Secret);
        DataKey.Dispose();
    }

    private ReadOnlyCollection<Account> Own(IReadOnlyList<Account> accounts)
    {
        foreach (var account in accounts) _secrets.Add(account.Secret);
        return accounts.ToList().AsReadOnly();
    }
}
