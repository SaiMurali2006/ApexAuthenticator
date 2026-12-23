using ApexAuth.Core.Models;
using ApexAuth.Core.Vault;
using Xunit.Abstractions;

namespace ApexAuth.Core.Tests.Vault;

public sealed class VaultServiceTests(ITestOutputHelper output) : VaultTestBase
{
    [Fact]
    public void Lifecycle_reports_each_state()
    {
        var vault = NewService();
        Assert.Equal(VaultState.Missing, vault.State);
        vault.Create(Password);
        Assert.Equal(VaultState.Unlocked, vault.State);
        vault.Lock();
        Assert.Equal(VaultState.Locked, vault.State);
        vault.Unlock(Password);
        Assert.Equal(VaultState.Unlocked, vault.State);
        vault.Dispose();
        Assert.Equal(VaultState.Locked, vault.State);
    }

    [Fact]
    public void Accounts_survive_a_round_trip_with_every_field()
    {
        var accounts = new[]
        {
            Totp("GitHub", 1, "test@example.com"),
            new Account
            {
                Issuer = "Ünïcödé \"日本\"", Name = "", Secret = [0, 255, 128], Type = OtpType.Hotp, Algorithm = OtpHash.Sha512,
                Digits = 8, Period = 60, Counter = long.MaxValue, CreatedUtc = new DateTime(638000000000000001, DateTimeKind.Utc)
            },
            new Account { Issuer = "Steam", Name = "x", Secret = [1], Algorithm = OtpHash.Sha256, Digits = 7 }
        };
        var vault = NewVault(accounts);

        Assert.Equal(Describe(accounts), Describe(vault.Accounts));
        Assert.Equal(Describe(accounts), Describe(Reopen().Accounts));
    }

    [Fact]
    public void An_empty_vault_round_trips()
    {
        NewVault();
        Assert.Empty(Reopen().Accounts);
    }

    [Fact]
    public void Production_cost_is_256_MiB_and_4_passes()
    {
        Assert.Equal(new KdfCost(256 * 1024, 4), KdfCost.Default);

        using var vault = new VaultService(Dir);
        vault.Create(Password);
        vault.Lock();

        var slot = ParseJson(DiskBytes)["slots"]!["password"]!;
        Assert.Equal(262144, (int)slot["memoryKiB"]!);
        Assert.Equal(4, (int)slot["passes"]!);
        Assert.Equal(1, (int)slot["lanes"]!);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        vault.Unlock(Password);
        output.WriteLine($"Unlock at the production cost: {watch.ElapsedMilliseconds} ms");
        Assert.Equal(VaultState.Unlocked, vault.State);
    }

    [Theory]
    [InlineData("correct horse batterY")]
    [InlineData("correct horse battery ")]
    [InlineData("")]
    public void A_wrong_password_is_reported_as_wrong(string password)
    {
        NewVault(Totp("A", 1));
        var before = DiskBytes;
        var vault = NewService();

        Assert.Throws<WrongPasswordException>(() => vault.Unlock(password));
        Assert.False(vault.VerifyPassword(password));
        Assert.True(vault.VerifyPassword(Password));
        Assert.Equal(VaultState.Locked, vault.State);
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void VerifyPassword_works_while_unlocked()
    {
        var vault = NewVault();
        Assert.True(vault.VerifyPassword(Password));
        Assert.False(vault.VerifyPassword(OtherPassword));
        Assert.Equal(VaultState.Unlocked, vault.State);
    }

    [Fact]
    public void Create_never_replaces_an_existing_vault()
    {
        NewVault(Totp("A", 1));
        var before = DiskBytes;
        Assert.Throws<InvalidOperationException>(() => NewService().Create(OtherPassword));
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void New_passwords_must_meet_the_minimum_length()
    {
        const string tooShort = "123456789";
        Assert.Throws<ArgumentException>(() => NewService().Create(tooShort));
        Assert.False(File.Exists(VaultPath));

        var vault = NewVault();
        Assert.Throws<ArgumentException>(() => vault.ChangePassword(Password, tooShort));
        Assert.Throws<ArgumentException>(() => vault.ExportBackup(Path.Combine(Dir, "backup"), tooShort));
        Assert.True(vault.VerifyPassword(Password));
    }

    [Fact]
    public void Everything_that_needs_an_open_vault_throws_while_locked()
    {
        var vault = NewVault(Totp("A", 1));
        var id = vault.Accounts[0].Id;
        vault.Lock();

        Assert.Empty(vault.Accounts);
        Assert.Throws<VaultLockedException>(() => vault.AddRange([Totp("B", 2)]));
        Assert.Throws<VaultLockedException>(() => vault.Update(Totp("B", 2)));
        Assert.Throws<VaultLockedException>(() => vault.Remove(id));
        Assert.Throws<VaultLockedException>(() => vault.Move(id, 0));
        Assert.Throws<VaultLockedException>(() => vault.NextHotpCode(id));
        Assert.Throws<VaultLockedException>(() => vault.ChangePassword(Password, OtherPassword));
        Assert.Throws<VaultLockedException>(() => vault.EnableQuickUnlock(new byte[32], new byte[256]));
        Assert.Throws<VaultLockedException>(vault.DisableQuickUnlock);
        Assert.Throws<VaultLockedException>(() => vault.ExportBackup(Path.Combine(Dir, "backup"), Password));
        Assert.Throws<VaultLockedException>(() => vault.ImportBackup(VaultPath, Password));
    }

    [Fact]
    public void Lock_zeroes_every_secret_that_was_handed_out()
    {
        var vault = NewVault(Totp("Kept", 1), Totp("Edited", 2), Totp("Removed", 3));
        var secrets = vault.Accounts.Select(account => account.Secret).ToList();

        var edited = vault.Accounts[1];
        vault.Update(new Account { Id = edited.Id, Issuer = "Edited", Secret = [9, 9, 9] });
        secrets.Add(edited.Secret);
        vault.Remove(vault.Accounts[2].Id);
        Assert.All(secrets, secret => Assert.Contains(secret, b => b != 0));

        vault.Lock();
        Assert.All(secrets, secret => Assert.All(secret, b => Assert.Equal(0, b)));
    }

    [Fact]
    public void Ending_a_session_destroys_its_data_key()
    {
        var key = VaultCrypto.NewDataKey();
        var file = VaultFile.Seal(key, new KeySlots { Password = VaultCrypto.WrapWithPassword(key, Password, FastCost) }, []);
        new VaultSession(key, file, []).Dispose();
        Assert.Throws<ObjectDisposedException>(() => key.Export(NSec.Cryptography.KeyBlobFormat.RawSymmetricKey));
    }

    [Fact]
    public void AddRange_keeps_its_own_copy_of_each_secret()
    {
        var mine = Totp("A", 1);
        var expected = mine.Secret.ToArray();
        var vault = NewVault(mine);

        Array.Clear(mine.Secret);
        mine.Issuer = "changed";
        Assert.Equal(expected, vault.Accounts[0].Secret);
        Assert.Equal("A", vault.Accounts[0].Issuer);

        vault.Lock();
        var theirs = Totp("B", 2);
        Reopen().AddRange([theirs]);
        Assert.Equal(Totp("B", 2).Secret, theirs.Secret);
    }

    [Fact]
    public void AddRange_skips_the_same_credential_and_keeps_different_ones()
    {
        var vault = NewVault(Totp("A", 1));
        Account Variant(Action<Account> change)
        {
            var account = Totp("A", 1);
            change(account);
            return account;
        }

        var result = vault.AddRange(
        [
            Variant(a => a.Issuer = "Renamed"),
            Variant(a => a.Type = OtpType.Hotp),
            Variant(a => a.Algorithm = OtpHash.Sha256),
            Variant(a => a.Digits = 8),
            Variant(a => a.Period = 60),
            Variant(a => a.Secret[0] ^= 1),
            Variant(a => a.Period = 60)
        ]);

        Assert.Equal(new ImportResult(5, 2), result);
        Assert.Equal(6, Reopen().Accounts.Count);
    }

    [Fact]
    public void AddRange_replaces_colliding_and_empty_ids()
    {
        var first = Totp("A", 1);
        var collides = Totp("B", 2);
        collides.Id = first.Id;
        var empty = Totp("C", 3);
        empty.Id = Guid.Empty;
        var vault = NewVault(first, collides, empty);

        Assert.Equal(first.Id, vault.Accounts[0].Id);
        Assert.Equal(3, vault.Accounts.Select(account => account.Id).Distinct().Count());
        Assert.DoesNotContain(vault.Accounts, account => account.Id == Guid.Empty);
        Assert.Equal(first.Id, collides.Id);
    }

    [Fact]
    public void Adding_only_duplicates_does_not_touch_the_file()
    {
        var vault = NewVault(Totp("A", 1));
        var before = DiskBytes;
        Assert.Equal(new ImportResult(0, 1), vault.AddRange([Totp("A", 1)]));
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void Update_changes_the_live_object_and_persists()
    {
        var vault = NewVault(Totp("A", 1), Totp("B", 2));
        var live = vault.Accounts[0];
        byte[] secret = [7, 7, 7, 7];
        vault.Update(new Account { Id = live.Id, Issuer = "New", Name = "me", Secret = secret, Digits = 8 });

        Assert.Same(live, vault.Accounts[0]);
        Assert.Equal("New", live.Issuer);
        Assert.NotSame(secret, live.Secret);
        Assert.Equal(Describe(vault.Accounts), Describe(Reopen().Accounts));
    }

    [Fact]
    public void Update_accepts_the_live_object_itself()
    {
        var vault = NewVault(Totp("A", 1));
        vault.Accounts[0].Name = "renamed";
        vault.Update(vault.Accounts[0]);
        Assert.Equal("renamed", Reopen().Accounts[0].Name);
        Assert.Equal(Totp("A", 1).Secret, vault.Accounts[0].Secret);
    }

    [Fact]
    public void Remove_and_move_persist_the_new_order()
    {
        var vault = NewVault(Totp("A", 1), Totp("B", 2), Totp("C", 3), Totp("D", 4));
        string Order(VaultService service) => string.Concat(service.Accounts.Select(account => account.Issuer));
        Guid Id(string issuer) => vault.Accounts.Single(account => account.Issuer == issuer).Id;

        vault.Move(Id("A"), 2);
        Assert.Equal("BCAD", Order(vault));
        vault.Move(Id("D"), 0);
        Assert.Equal("DBCA", Order(vault));
        vault.Move(Id("B"), 1);
        Assert.Equal("DBCA", Order(vault));
        vault.Remove(Id("B"));
        Assert.Equal("DCA", Order(vault));
        Assert.Equal("DCA", Order(Reopen()));

        Assert.Throws<ArgumentOutOfRangeException>(() => vault.Move(Id("A"), 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => vault.Move(Id("A"), -1));
    }

    [Fact]
    public void A_removed_account_can_be_added_back()
    {
        var vault = NewVault(Totp("A", 1));
        var removed = vault.Accounts[0];
        vault.Remove(removed.Id);
        vault.AddRange([removed]);
        Assert.Equal(Totp("A", 1).Secret, Reopen().Accounts[0].Secret);
    }

    [Fact]
    public void Unknown_ids_are_refused()
    {
        var vault = NewVault(Totp("A", 1));
        Assert.Throws<KeyNotFoundException>(() => vault.Update(Totp("B", 2)));
        Assert.Throws<KeyNotFoundException>(() => vault.Remove(Guid.NewGuid()));
        Assert.Throws<KeyNotFoundException>(() => vault.Move(Guid.NewGuid(), 0));
        Assert.Throws<KeyNotFoundException>(() => vault.NextHotpCode(Guid.NewGuid()));
    }

    [Fact]
    public void Accounts_that_could_not_be_read_back_are_never_saved()
    {
        var vault = NewVault(Totp("A", 1));
        var before = DiskBytes;
        Account Broken(Action<Account> change)
        {
            var account = Totp("B", 2);
            change(account);
            return account;
        }

        Assert.All(
            new[]
            {
                Broken(a => a.Secret = []), Broken(a => a.Secret = null!), Broken(a => a.Digits = 5), Broken(a => a.Digits = 9),
                Broken(a => a.Period = 0), Broken(a => a.Counter = -1), Broken(a => a.Issuer = null!), Broken(a => a.Name = null!),
                Broken(a => a.Type = (OtpType)9), Broken(a => a.Algorithm = (OtpHash)9)
            },
            account =>
            {
                Assert.Throws<ArgumentException>(() => vault.AddRange([Totp("Good", 3), account]));
                account.Id = vault.Accounts[0].Id;
                Assert.Throws<ArgumentException>(() => vault.Update(account));
            });

        Assert.Equal("A", Assert.Single(vault.Accounts).Issuer);
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void Advancing_a_counter_persists_it()
    {
        var vault = NewVault(Hotp("H", 1, counter: 41), Totp("T", 2));
        Assert.Equal(42, vault.AdvanceCounter(vault.Accounts[0].Id).Counter);
        Assert.Equal(42, vault.Accounts[0].Counter);
        Assert.Equal(42, Reopen().Accounts[0].Counter);
        Assert.Throws<InvalidOperationException>(() => vault.NextHotpCode(vault.Accounts[1].Id));
    }

    [Fact]
    public void An_exhausted_counter_does_not_wrap()
    {
        var vault = NewVault(Hotp("H", 1, counter: long.MaxValue));
        Assert.Throws<OverflowException>(() => vault.NextHotpCode(vault.Accounts[0].Id));
        Assert.Equal(long.MaxValue, vault.Accounts[0].Counter);
    }

    [Fact(Skip = "OtpGenerator.Generate is still a stub on this branch; remove this Skip once Otp/ is merged.")]
    public void NextHotpCode_returns_the_code_for_the_incremented_counter()
    {
        var account = Hotp("RFC 4226", 1);
        account.Secret = "12345678901234567890"u8.ToArray();
        var vault = NewVault(account);
        var id = vault.Accounts[0].Id;

        Assert.Equal(["287082", "359152", "969429"], new[] { vault.NextHotpCode(id), vault.NextHotpCode(id), vault.NextHotpCode(id) });
        Assert.Equal(3, Reopen().Accounts[0].Counter);
    }

    [Fact]
    public void ChangePassword_invalidates_the_old_password_quick_unlock_and_data_key()
    {
        var signature = new byte[256];
        Random.Shared.NextBytes(signature);
        var vault = NewVault(Totp("A", 1));
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), signature);
        var before = ParseJson(DiskBytes);

        vault.ChangePassword(Password, OtherPassword);

        Assert.False(vault.HasQuickUnlock);
        Assert.Equal(["data.vault"], Directory.GetFileSystemEntries(Dir).Select(Path.GetFileName));
        var fresh = NewService();
        Assert.False(fresh.HasQuickUnlock);
        Assert.Throws<WrongPasswordException>(() => fresh.Unlock(Password));
        Assert.Throws<InvalidOperationException>(() => fresh.UnlockWithSignature(signature));
        Assert.Equal(Describe(vault.Accounts), Describe(Reopen(OtherPassword).Accounts));

        // The old slots still open, but only to a data key that no longer fits.
        var spliced = ParseJson(DiskBytes);
        spliced["slots"] = before["slots"]!.DeepClone();
        WriteJson(spliced);
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
        Assert.Throws<VaultCorruptException>(() => NewService().UnlockWithSignature(signature));
    }

    [Fact]
    public void The_vault_stays_usable_after_ChangePassword()
    {
        var vault = NewVault(Totp("A", 1));
        vault.ChangePassword(Password, OtherPassword);
        vault.AddRange([Totp("B", 2)]);
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), new byte[256]);
        Assert.Equal(2, Reopen(OtherPassword).Accounts.Count);
    }

    [Fact]
    public void ChangePassword_checks_the_current_password()
    {
        var vault = NewVault(Totp("A", 1));
        var before = DiskBytes;
        Assert.Throws<WrongPasswordException>(() => vault.ChangePassword("not the password", OtherPassword));
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void Unlocking_an_open_vault_with_a_wrong_password_keeps_it_open()
    {
        var vault = NewVault(Totp("A", 1));
        Assert.Throws<WrongPasswordException>(() => vault.Unlock(OtherPassword));
        Assert.Equal(Totp("A", 1).Secret, vault.Accounts[0].Secret);
    }
}
