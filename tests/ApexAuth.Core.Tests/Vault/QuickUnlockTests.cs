using ApexAuth.Core.Vault;

namespace ApexAuth.Core.Tests.Vault;

public sealed class QuickUnlockTests : VaultTestBase
{
    // Windows Hello signs with RSA-2048, so real signatures are 256 bytes.
    private static readonly byte[] Signature = Enumerable.Range(0, 256).Select(i => (byte)(i * 7)).ToArray();

    [Fact]
    public void The_signature_opens_the_vault()
    {
        var vault = NewVault(Totp("A", 1));
        Assert.False(vault.HasQuickUnlock);
        var challenge = VaultService.NewQuickUnlockChallenge();
        vault.EnableQuickUnlock(challenge, Signature);
        Assert.True(vault.HasQuickUnlock);
        var accounts = Describe(vault.Accounts);

        var locked = NewService();
        Assert.True(locked.HasQuickUnlock);
        Assert.Equal(challenge, locked.QuickUnlockChallenge);
        locked.UnlockWithSignature(Signature);
        Assert.Equal(accounts, Describe(locked.Accounts));

        // A session opened this way can still save, and the password keeps working.
        locked.AddRange([Totp("B", 2)]);
        Assert.Equal(2, Reopen().Accounts.Count);
        Assert.True(NewService().HasQuickUnlock);
    }

    [Fact]
    public void Only_the_enrolled_signature_verifies()
    {
        var vault = NewVault();
        Assert.Throws<InvalidOperationException>(() => vault.VerifySignature(Signature));
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
        Assert.True(vault.VerifySignature(Signature));
        Assert.All(new[] { [], Signature[..^1], new byte[256] }, signature => Assert.False(vault.VerifySignature(signature)));
        vault.Lock();
        Assert.Throws<VaultLockedException>(() => vault.VerifySignature(Signature));
    }

    [Fact]
    public void A_wrong_signature_is_refused()
    {
        var vault = NewVault();
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
        vault.Lock();

        var altered = Signature.ToArray();
        altered[^1] ^= 1;
        Assert.All(new[] { altered, [], Signature[..^1], new byte[256] },
            signature => Assert.Throws<WrongPasswordException>(() => vault.UnlockWithSignature(signature)));
        Assert.Equal(VaultState.Locked, vault.State);
    }

    [Fact]
    public void Disabling_removes_the_slot_from_disk()
    {
        var vault = NewVault();
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
        vault.DisableQuickUnlock();

        Assert.False(vault.HasQuickUnlock);
        Assert.False(ParseJson(DiskBytes)["slots"]!.AsObject().ContainsKey("hello"));
        var locked = NewService();
        Assert.False(locked.HasQuickUnlock);
        Assert.Throws<InvalidOperationException>(() => locked.QuickUnlockChallenge);
        Assert.Throws<InvalidOperationException>(() => locked.UnlockWithSignature(Signature));
        vault.DisableQuickUnlock();
    }

    [Fact]
    public void Weak_or_malformed_input_cannot_enable_it()
    {
        var vault = NewVault();
        Assert.Throws<ArgumentException>(() => vault.EnableQuickUnlock(new byte[31], Signature));
        Assert.Throws<ArgumentException>(() => vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), new byte[31]));
        Assert.False(vault.HasQuickUnlock);
    }

    [Fact]
    public void Challenges_are_random_and_never_shared()
    {
        Assert.Equal(32, VaultService.NewQuickUnlockChallenge().Length);
        Assert.NotEqual(VaultService.NewQuickUnlockChallenge(), VaultService.NewQuickUnlockChallenge());

        var vault = NewVault();
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
        Array.Clear(vault.QuickUnlockChallenge);
        Assert.Contains(vault.QuickUnlockChallenge, b => b != 0);
    }

    [Fact]
    public void A_missing_or_damaged_vault_has_no_quick_unlock()
    {
        Assert.False(NewService().HasQuickUnlock);
        File.WriteAllText(VaultPath, "garbage");
        Assert.False(NewService().HasQuickUnlock);
    }
}
