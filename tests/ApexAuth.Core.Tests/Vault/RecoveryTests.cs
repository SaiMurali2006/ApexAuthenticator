using ApexAuth.Core.Models;
using ApexAuth.Core.Security;
using ApexAuth.Core.Vault;

namespace ApexAuth.Core.Tests.Vault;

public sealed class RecoveryTests : VaultTestBase
{
    private static readonly byte[] Signature = Enumerable.Range(0, 256).Select(i => (byte)(i * 5)).ToArray();
    private readonly RecoveryPhrase _phrase = RecoveryPhrase.Create();
    private readonly RecoveryPhrase _other = RecoveryPhrase.Create();

    private string BackupPath => Path.Combine(Dir, "backup.apexauth");

    private VaultService NewVaultWithPhrase(params Account[] accounts)
    {
        var vault = NewVault(accounts);
        vault.SetRecoveryPhrase(_phrase);
        return vault;
    }

    [Fact]
    public void The_phrase_replaces_a_forgotten_password()
    {
        var vault = NewVault(Totp("A", 1), Hotp("H", 2, counter: 9));
        Assert.False(vault.HasRecoveryPhrase);
        vault.SetRecoveryPhrase(_phrase);
        Assert.True(vault.HasRecoveryPhrase);
        var accounts = Describe(vault.Accounts);

        var locked = NewService();
        Assert.True(locked.HasRecoveryPhrase);
        Assert.True(locked.VerifyRecoveryPhrase(_phrase));
        Assert.Equal(VaultState.Locked, locked.State);
        locked.Recover(_phrase, OtherPassword);
        Assert.Equal(accounts, Describe(locked.Accounts));

        Assert.Throws<WrongPasswordException>(() => Reopen());
        Assert.Equal(accounts, Describe(Reopen(OtherPassword).Accounts));

        // The session can save, and the same phrase works again.
        locked.AddRange([Totp("B", 3)]);
        var again = NewService();
        again.Recover(_phrase, Password);
        Assert.Equal(3, again.Accounts.Count);
    }

    [Fact]
    public void Another_phrase_is_refused_and_changes_nothing()
    {
        NewVaultWithPhrase(Totp("A", 1));
        var before = DiskBytes;
        var vault = NewService();
        Assert.False(vault.VerifyRecoveryPhrase(_other));
        Assert.Throws<WrongRecoveryPhraseException>(() => vault.Recover(_other, OtherPassword));
        Assert.Equal(VaultState.Locked, vault.State);
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void Recovering_needs_a_good_new_password_and_a_working_disk()
    {
        NewVaultWithPhrase(Totp("A", 1));
        var before = DiskBytes;
        var vault = NewService();
        Assert.Throws<ArgumentException>(() => vault.Recover(_phrase, "123456789"));
        using (BlockReplace()) Assert.ThrowsAny<SystemException>(() => vault.Recover(_phrase, OtherPassword));
        Assert.Equal(VaultState.Locked, vault.State);
        Assert.Equal(before, DiskBytes);
        Assert.Single(Reopen().Accounts);
    }

    [Fact]
    public void Recovering_replaces_the_data_key_and_turns_quick_unlock_off()
    {
        var vault = NewVaultWithPhrase(Totp("A", 1));
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
        var old = VaultFile.Parse(DiskBytes);
        vault.Lock();
        vault.Recover(_phrase, OtherPassword);

        Assert.False(vault.HasQuickUnlock);
        Assert.True(vault.HasRecoveryPhrase);
        using var oldKey = VaultCrypto.Unwrap(old.Slots.Password, Password);
        Assert.Throws<VaultCorruptException>(() => VaultFile.Parse(DiskBytes).OpenPayload(oldKey));
    }

    [Fact]
    public void A_replaced_phrase_stops_working()
    {
        var vault = NewVaultWithPhrase(Totp("A", 1));
        vault.SetRecoveryPhrase(_other);
        vault.Lock();
        Assert.False(vault.VerifyRecoveryPhrase(_phrase));
        Assert.Throws<WrongRecoveryPhraseException>(() => vault.Recover(_phrase, OtherPassword));
        vault.Recover(_other, OtherPassword);
        Assert.Single(vault.Accounts);
    }

    [Fact]
    public void A_removed_phrase_leaves_no_trace()
    {
        var vault = NewVaultWithPhrase(Totp("A", 1));
        vault.RemoveRecoveryPhrase();
        Assert.False(vault.HasRecoveryPhrase);
        Assert.False(ParseJson(DiskBytes)["slots"]!.AsObject().ContainsKey("recovery"));
        vault.RemoveRecoveryPhrase();
        vault.ChangePassword(Password, OtherPassword);
        Assert.False(vault.HasRecoveryPhrase);

        vault.Lock();
        Assert.False(vault.HasRecoveryPhrase);
        Assert.Throws<InvalidOperationException>(() => vault.VerifyRecoveryPhrase(_phrase));
        Assert.Throws<InvalidOperationException>(() => vault.Recover(_phrase, OtherPassword));
        vault.Unlock(OtherPassword);
        Assert.Single(vault.Accounts);
    }

    [Fact]
    public void The_phrase_survives_password_changes_and_other_saves()
    {
        var vault = NewVaultWithPhrase(Totp("A", 1));
        vault.ChangePassword(Password, OtherPassword);
        vault.AddRange([Totp("B", 2)]);
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
        vault.DisableQuickUnlock();
        vault.ChangePassword(OtherPassword, Password);

        var locked = NewService();
        locked.Recover(_phrase, OtherPassword);
        Assert.Equal(2, locked.Accounts.Count);
    }

    // Windows Hello can confirm this, and then the app never sees the password.
    [Fact]
    public void Setting_a_phrase_does_not_need_the_password_and_keeps_the_other_slots()
    {
        var vault = NewVault(Totp("A", 1));
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
        var hello = NewService();
        hello.UnlockWithSignature(Signature);
        hello.SetRecoveryPhrase(_phrase);

        Assert.Single(Reopen().Accounts);
        hello.UnlockWithSignature(Signature);
        Assert.True(NewService().VerifyRecoveryPhrase(_phrase));
    }

    [Fact]
    public void Backups_open_with_the_phrase()
    {
        var vault = NewVault(Totp("A", 1), Hotp("H", 2, counter: 9));
        vault.ExportBackup(BackupPath, Password);
        Assert.False(VaultService.BackupHasRecoveryPhrase(BackupPath));
        Assert.Throws<InvalidOperationException>(() => vault.ImportBackup(BackupPath, _phrase));

        vault.SetRecoveryPhrase(_phrase);
        vault.ExportBackup(BackupPath, OtherPassword);
        Assert.True(VaultService.BackupHasRecoveryPhrase(BackupPath));
        var accounts = Describe(vault.Accounts);

        var other = NewService(Path.Combine(Dir, "other"));
        other.Create(Password);
        Assert.Throws<WrongRecoveryPhraseException>(() => other.ImportBackup(BackupPath, _other));
        Assert.Empty(other.Accounts);
        Assert.Equal(new ImportResult(2, 0), other.ImportBackup(BackupPath, _phrase));
        Assert.Equal(accounts, Describe(other.Accounts));
        // The backup's phrase stays with the backup.
        Assert.False(other.HasRecoveryPhrase);

        // An older backup keeps the phrase it was made with.
        vault.SetRecoveryPhrase(_other);
        Assert.Equal(new ImportResult(0, 2), vault.ImportBackup(BackupPath, _phrase));
        Assert.Throws<WrongRecoveryPhraseException>(() => vault.ImportBackup(BackupPath, _other));
    }

    [Fact]
    public void Backups_do_not_reveal_the_vaults_own_data_key()
    {
        var vault = NewVaultWithPhrase(Totp("A", 1));
        vault.ExportBackup(BackupPath, OtherPassword);
        var backup = VaultFile.Parse(File.ReadAllBytes(BackupPath));
        using var backupKey = VaultCrypto.Unwrap(backup.Slots.Recovery!, _phrase);
        Assert.Throws<VaultCorruptException>(() => VaultFile.Parse(DiskBytes).OpenPayload(backupKey));
    }

    // Someone who can edit the file but not open it writes in their own phrase, hoping that the next password change wraps the new data key for it.
    [Fact]
    public void A_planted_key_is_never_trusted()
    {
        NewVaultWithPhrase(Totp("A", 1));
        var file = VaultFile.Parse(DiskBytes);
        using var guess = VaultCrypto.NewDataKey();
        var planted = VaultCrypto.WrapForRecovery(guess, VaultCrypto.RecoveryPublicKey(_other));

        foreach (var slot in new[] { planted, file.Slots.Recovery! with { PublicKey = planted.PublicKey }, null })
        {
            File.WriteAllBytes(VaultPath, (file with { Slots = file.Slots with { Recovery = slot } }).Serialize());
            Assert.Throws<VaultCorruptException>(() => Reopen());
        }

        var withoutPhrase = NewService(Path.Combine(Dir, "other"));
        withoutPhrase.Create(Password);
        file = VaultFile.Parse(File.ReadAllBytes(withoutPhrase.VaultPath));
        File.WriteAllBytes(VaultPath, (file with { Slots = file.Slots with { Recovery = planted } }).Serialize());
        Assert.Throws<VaultCorruptException>(() => Reopen());
    }

    [Fact]
    public void Neither_the_words_nor_the_same_wrapping_ever_reach_the_disk()
    {
        var vault = NewVaultWithPhrase();
        var ephemeralKeys = new HashSet<string>();
        for (var i = 0; i < 20; i++)
        {
            vault.SetRecoveryPhrase(_phrase);
            Assert.True(ephemeralKeys.Add((string)ParseJson(DiskBytes)["slots"]!["recovery"]!["ephemeralKey"]!));
            vault.ChangePassword(Password, Password);
            Assert.True(ephemeralKeys.Add((string)ParseJson(DiskBytes)["slots"]!["recovery"]!["ephemeralKey"]!));
        }

        var slot = VaultFile.Parse(DiskBytes).Slots.Recovery!;
        Assert.False(slot.PublicKey.AsSpan(0, 16).SequenceEqual(_phrase.CopyEntropy()));
        Assert.DoesNotContain(Convert.ToBase64String(_phrase.CopyEntropy())[..20], File.ReadAllText(VaultPath));
    }

    // Keys that force the shared secret to zero, whatever the phrase is.
    [Fact]
    public void A_degenerate_public_key_is_refused()
    {
        NewVaultWithPhrase();
        var slot = VaultFile.Parse(DiskBytes).Slots.Recovery!;
        Assert.Throws<WrongRecoveryPhraseException>(() => VaultCrypto.Unwrap(slot with { EphemeralKey = new byte[32] }, _phrase));
        using var key = VaultCrypto.NewDataKey();
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => VaultCrypto.WrapForRecovery(key, new byte[32]));
    }

    [Fact]
    public void A_cleared_phrase_cannot_be_set()
    {
        var vault = NewVault(Totp("A", 1));
        var before = DiskBytes;
        _phrase.Dispose();
        Assert.Throws<ObjectDisposedException>(() => vault.SetRecoveryPhrase(_phrase));
        Assert.False(vault.HasRecoveryPhrase);
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void A_missing_damaged_or_locked_vault_has_no_use_for_a_phrase()
    {
        var vault = NewService();
        Assert.False(vault.HasRecoveryPhrase);
        Assert.False(VaultService.BackupHasRecoveryPhrase(BackupPath));
        File.WriteAllText(VaultPath, "garbage");
        Assert.False(vault.HasRecoveryPhrase);
        Assert.Throws<VaultCorruptException>(() => vault.VerifyRecoveryPhrase(_phrase));
        Assert.Throws<VaultLockedException>(() => vault.SetRecoveryPhrase(_phrase));
        Assert.Throws<VaultLockedException>(vault.RemoveRecoveryPhrase);
        Assert.Throws<VaultLockedException>(() => vault.ImportBackup(BackupPath, _phrase));
    }
}
