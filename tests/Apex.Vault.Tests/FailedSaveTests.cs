namespace Apex.Vault.Tests;

public sealed class FailedSaveTests : VaultTestBase
{
    private static readonly byte[] Signature = Enumerable.Repeat((byte)5, 256).ToArray();

    private static readonly Dictionary<string, Action<Vault<Entry>>> Mutations = new()
    {
        ["add"] = vault => vault.AddRange([Item("New", 50)]),
        ["update"] = vault => vault.Update(new() { Id = vault.Items[0].Id, Title = "Changed", Secret = [1, 2, 3] }),
        ["update live object"] = vault =>
        {
            var live = vault.Items[0];
            live.Title = "Changed";
            live.Secret = [1, 2, 3];
            vault.Update(live);
        },
        ["remove"] = vault => vault.Remove(vault.Items[0].Id),
        ["move"] = vault => vault.Move(vault.Items[0].Id, 2),
        ["enable quick unlock"] = vault => vault.EnableQuickUnlock(QuickUnlock.NewChallenge(), new byte[256]),
        ["disable quick unlock"] = vault => vault.DisableQuickUnlock(),
        ["set recovery phrase"] = vault => vault.SetRecoveryPhrase(RecoveryPhrase.Create()),
        ["remove recovery phrase"] = vault => vault.RemoveRecoveryPhrase(),
        ["change password"] = vault => vault.ChangePassword(Password, OtherPassword)
    };

    public static TheoryData<string, bool> Cases()
    {
        var data = new TheoryData<string, bool>();
        foreach (var name in Mutations.Keys)
        {
            data.Add(name, true);
            data.Add(name, false);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Memory_and_disk_are_unchanged(string mutation, bool failWhileReplacing)
    {
        var vault = NewVault(Item("A", 1), Item("B", 20), Item("H", 40, rank: 7));
        vault.EnableQuickUnlock(QuickUnlock.NewChallenge(), Signature);
        using var phrase = RecoveryPhrase.Create();
        vault.SetRecoveryPhrase(phrase);
        var accounts = Describe(vault.Items);
        var challenge = vault.QuickUnlockChallenge;
        var disk = DiskBytes;

        var temp = VaultPath + AtomicFile.TempSuffix;
        if (failWhileReplacing)
        {
            using (BlockReplace()) AssertFails();
            Assert.False(File.Exists(temp));
        }
        else
        {
            Directory.CreateDirectory(temp);
            AssertFails();
            Directory.Delete(temp);
        }

        // The session still works: the next save succeeds and everything is where it was.
        vault.AddRange([Item("Later", 90)]);
        var reopened = Reopen();
        Assert.Equal(accounts, Describe(reopened.Items.SkipLast(1)));
        reopened.UnlockWithSignature(Signature);
        Assert.True(NewService().VerifyRecoveryPhrase(phrase));

        void AssertFails()
        {
            Assert.ThrowsAny<SystemException>(() => Mutations[mutation](vault));
            Assert.Equal(accounts, Describe(vault.Items));
            Assert.Equal(challenge, vault.QuickUnlockChallenge);
            Assert.True(vault.VerifyPassword(Password));
            Assert.Equal(disk, DiskBytes);
        }
    }

    [Fact]
    public void What_a_failed_save_restores_is_still_wiped_after_a_later_edit()
    {
        var vault = NewVault(Item("A", 1));
        var live = vault.Items[0];
        live.Title = "Changed";
        using (BlockReplace()) Assert.ThrowsAny<SystemException>(() => vault.Update(live));
        var restored = live.Secret;

        vault.Update(new() { Id = live.Id, Title = "Changed", Secret = [1, 2, 3] });
        vault.Lock();
        Assert.All(restored, value => Assert.Equal(0, value));
    }

    [Fact]
    public void A_failed_create_leaves_nothing_behind()
    {
        var vault = NewService();
        Directory.CreateDirectory(VaultPath + AtomicFile.TempSuffix);
        Assert.ThrowsAny<SystemException>(() => vault.Create(Password));
        Assert.Equal(VaultState.Missing, vault.State);
    }

    [Fact]
    public void A_leftover_temp_file_from_a_crash_is_replaced()
    {
        var vault = NewVault();
        File.WriteAllText(VaultPath + AtomicFile.TempSuffix, new string('x', 100_000));
        vault.AddRange([Item("A", 1)]);
        Assert.False(File.Exists(VaultPath + AtomicFile.TempSuffix));
        Assert.Single(Reopen().Items);
    }
}
