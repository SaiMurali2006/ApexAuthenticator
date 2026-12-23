using ApexAuth.Core.Security;
using ApexAuth.Core.Vault;

namespace ApexAuth.Core.Tests.Vault;

public sealed class FailedSaveTests : VaultTestBase
{
    private static readonly byte[] Signature = Enumerable.Repeat((byte)5, 256).ToArray();

    private static readonly Dictionary<string, Action<VaultService>> Mutations = new()
    {
        ["add"] = vault => vault.AddRange([Totp("New", 50)]),
        ["update"] = vault => vault.Update(new() { Id = vault.Accounts[0].Id, Issuer = "Changed", Secret = [1, 2, 3] }),
        ["update live object"] = vault =>
        {
            var live = vault.Accounts[0];
            live.Issuer = "Changed";
            live.Secret = [1, 2, 3];
            vault.Update(live);
        },
        ["remove"] = vault => vault.Remove(vault.Accounts[0].Id),
        ["move"] = vault => vault.Move(vault.Accounts[0].Id, 2),
        ["next hotp code"] = vault => vault.NextHotpCode(vault.Accounts[2].Id),
        ["enable quick unlock"] = vault => vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), new byte[256]),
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
        var vault = NewVault(Totp("A", 1), Totp("B", 20), Hotp("H", 40, counter: 7));
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
        using var phrase = RecoveryPhrase.Create();
        vault.SetRecoveryPhrase(phrase);
        var accounts = Describe(vault.Accounts);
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
        vault.AddRange([Totp("Later", 90)]);
        var reopened = Reopen();
        Assert.Equal(accounts, Describe(reopened.Accounts.SkipLast(1)));
        reopened.UnlockWithSignature(Signature);
        Assert.True(NewService().VerifyRecoveryPhrase(phrase));

        void AssertFails()
        {
            Assert.ThrowsAny<SystemException>(() => Mutations[mutation](vault));
            Assert.Equal(accounts, Describe(vault.Accounts));
            Assert.Equal(challenge, vault.QuickUnlockChallenge);
            Assert.True(vault.VerifyPassword(Password));
            Assert.Equal(disk, DiskBytes);
        }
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
        vault.AddRange([Totp("A", 1)]);
        Assert.False(File.Exists(VaultPath + AtomicFile.TempSuffix));
        Assert.Single(Reopen().Accounts);
    }
}
