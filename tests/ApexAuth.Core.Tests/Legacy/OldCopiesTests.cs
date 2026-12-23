using ApexAuth.Core.Tests.Vault;

namespace ApexAuth.Core.Tests.Legacy;

public sealed class OldCopiesTests : VaultTestBase
{
    [Fact]
    public void Finds_and_deletes_only_pre_upgrade_copies()
    {
        var vault = NewVault(Totp("GitHub", 1));
        Assert.Empty(vault.FindOldCopies());

        string[] old = ["data.v1.vault", "data.v1-2.vault", "data.vault.bak"];
        string[] unrelated = ["settings.json", "mine.vault-backup", "data.vault.txt"];
        foreach (var name in old.Concat(unrelated)) File.WriteAllText(Path.Combine(Dir, name), "x");

        Assert.Equal(old.Order(), vault.FindOldCopies().Select(Path.GetFileName).Order());
        vault.DeleteOldCopies();

        Assert.Empty(vault.FindOldCopies());
        Assert.All(unrelated, name => Assert.True(File.Exists(Path.Combine(Dir, name))));
        Assert.Single(Reopen().Accounts);
    }
}
