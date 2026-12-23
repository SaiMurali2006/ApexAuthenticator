using Apex.Tests;

namespace Apex.Vault.Tests;

public sealed class BackupTests : VaultTestBase
{
    private string BackupPath => Path.Combine(Dir, "backup.vault-backup");

    [Fact]
    public void A_backup_has_its_own_password_slot_and_no_quick_unlock()
    {
        var vault = NewVault(Item("A", 1));
        vault.EnableQuickUnlock(QuickUnlock.NewChallenge(), new byte[256]);
        vault.ExportBackup(BackupPath, OtherPassword);

        var original = Format.Parse(DiskBytes);
        var backup = Format.Parse(File.ReadAllBytes(BackupPath));
        Assert.Null(backup.Slots.Hello);
        Assert.Null(backup.Slots.Recovery);
        Assert.NotEqual(original.Slots.Password.Salt, backup.Slots.Password.Salt);
        Assert.Equal(original.Slots.Password.MemoryKiB, backup.Slots.Password.MemoryKiB);
        Assert.Equal(original.Slots.Password.Passes, backup.Slots.Password.Passes);
        Assert.Throws<WrongPasswordException>(() => Format.Crypto.Unwrap(backup.Slots.Password, Password));

        // Whoever opens the backup must not learn the vault's own data key.
        using var backupKey = Format.Crypto.Unwrap(backup.Slots.Password, OtherPassword);
        Assert.Throws<VaultCorruptException>(() => Format.OpenPayload(original, backupKey));
    }

    [Fact]
    public void Import_restores_items_and_then_skips_them()
    {
        var vault = NewVault(Item("A", 1), Item("H", 2, rank: 9));
        vault.ExportBackup(BackupPath, OtherPassword);
        var accounts = Describe(vault.Items);
        Assert.Equal(new ImportResult(0, 2), vault.ImportBackup(BackupPath, OtherPassword));

        var other = NewService(Path.Combine(Dir, "other"));
        other.Create(Password);
        Assert.Equal(new ImportResult(2, 0), other.ImportBackup(BackupPath, OtherPassword));
        Assert.Equal(accounts, Describe(other.Items));
        Assert.Equal(new ImportResult(0, 2), other.ImportBackup(BackupPath, OtherPassword));
    }

    [Fact]
    public void Imported_accounts_get_a_new_id_when_theirs_is_taken()
    {
        var vault = NewVault(Item("A", 1));
        vault.ExportBackup(BackupPath, OtherPassword);
        var id = vault.Items[0].Id;
        vault.Update(new Entry { Id = id, Title = "Replaced", Secret = [1, 2, 3] });

        Assert.Equal(new ImportResult(1, 0), vault.ImportBackup(BackupPath, OtherPassword));
        Assert.Equal(id, vault.Items[0].Id);
        Assert.NotEqual(id, vault.Items[1].Id);
        Assert.Equal(Item("A", 1).Secret, Reopen().Items[1].Secret);
    }

    [Fact]
    public void A_bad_import_changes_nothing()
    {
        var vault = NewVault(Item("A", 1));
        vault.ExportBackup(BackupPath, OtherPassword);
        var before = DiskBytes;

        Assert.Throws<WrongPasswordException>(() => vault.ImportBackup(BackupPath, Password));
        File.WriteAllText(BackupPath, "{}");
        Assert.Throws<VaultCorruptException>(() => vault.ImportBackup(BackupPath, OtherPassword));
        Assert.Throws<FileNotFoundException>(() => vault.ImportBackup(Path.Combine(Dir, "missing"), OtherPassword));
        Assert.Single(vault.Items);
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void Exporting_over_the_vault_itself_is_refused()
    {
        var vault = NewVault(Item("A", 1));
        var before = DiskBytes;
        Assert.Throws<IOException>(() => vault.ExportBackup(VaultPath.ToUpperInvariant(), OtherPassword));
        Assert.Throws<IOException>(() => vault.ExportBackup(Path.Combine(Dir, ".", "data.vault"), OtherPassword));
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void A_failed_export_keeps_the_existing_file()
    {
        var vault = NewVault(Item("A", 1));
        File.WriteAllText(BackupPath, "previous");
        using (Blocked.Replace(BackupPath))
            Assert.ThrowsAny<SystemException>(() => vault.ExportBackup(BackupPath, OtherPassword));
        Assert.Equal("previous", File.ReadAllText(BackupPath));
        Assert.False(File.Exists(BackupPath + AtomicFile.TempSuffix));
    }
}
