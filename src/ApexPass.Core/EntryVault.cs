using Apex.Vault;

namespace ApexPass.Core;

// The encrypted list of entries.
public static class EntryVault
{
    // Bound into every vault file and backup. Never change it.
    public const string App = "ApexPass";

    public static Vault<Entry> In(string directory) => new(App, directory, new EntryItems());
}
