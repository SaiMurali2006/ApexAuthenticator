using System.Security.Cryptography;
using Apex.Vault;

namespace ApexPass.Core;

// The encrypted list of entries.
public static class EntryVault
{
    // Bound into every vault file and backup. Never change it.
    public const string App = "ApexPass";

    public static Vault<Entry> In(string directory) => new(App, directory, new EntryItems());

    public static void SetFavourite(this Vault<Entry> vault, Guid id, bool favourite)
    {
        if (vault.State != VaultState.Unlocked) throw new VaultLockedException();
        var entry = vault.Items.FirstOrDefault(item => item.Id == id) ?? throw new KeyNotFoundException("That entry no longer exists.");
        var items = new EntryItems();
        var next = items.Copy(entry, id);
        try
        {
            next.Favourite = favourite;
            vault.Update(next);
        }
        finally
        {
            foreach (var secret in items.SecretsOf(next)) CryptographicOperations.ZeroMemory(secret);
        }
    }
}
