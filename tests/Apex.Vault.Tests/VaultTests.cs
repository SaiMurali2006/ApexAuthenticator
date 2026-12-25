using Xunit.Abstractions;

namespace Apex.Vault.Tests;

public sealed class VaultTests(ITestOutputHelper output) : VaultTestBase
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
    public void Items_survive_a_round_trip_with_every_field()
    {
        var items = new[]
        {
            Item("GitHub", 1),
            new Entry { Title = "Ünïcödé \"日本\"", Note = "x", Secret = [0, 255, 128], Kind = EntryKind.Locked, Rank = long.MaxValue, CreatedUtc = new DateTime(638000000000000001, DateTimeKind.Utc) },
            new Entry { Secret = [1] }
        };
        var vault = NewVault(items);

        Assert.Equal(Describe(items), Describe(vault.Items));
        Assert.Equal(Describe(items), Describe(Reopen().Items));
    }

    [Fact]
    public void An_empty_vault_round_trips()
    {
        NewVault();
        Assert.Empty(Reopen().Items);
    }

    [Fact]
    public void Production_cost_is_256_MiB_and_4_passes()
    {
        Assert.Equal(new KdfCost(256 * 1024, 4), KdfCost.Default);

        using var vault = new Vault<Entry>(App, Dir, new EntryItems());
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
        NewVault(Item("A", 1));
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
        NewVault(Item("A", 1));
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
        var vault = NewVault(Item("A", 1));
        var id = vault.Items[0].Id;
        vault.Lock();

        Assert.Empty(vault.Items);
        Assert.Throws<VaultLockedException>(() => vault.AddRange([Item("B", 2)]));
        Assert.Throws<VaultLockedException>(() => vault.Update(Item("B", 2)));
        Assert.Throws<VaultLockedException>(() => vault.Remove(id));
        Assert.Throws<VaultLockedException>(() => vault.Move(id, 0));
        Assert.Throws<VaultLockedException>(() => vault.ChangePassword(Password, OtherPassword));
        Assert.Throws<VaultLockedException>(() => vault.EnableQuickUnlock(new byte[32], new byte[256]));
        Assert.Throws<VaultLockedException>(vault.DisableQuickUnlock);
        Assert.Throws<VaultLockedException>(() => vault.ExportBackup(Path.Combine(Dir, "backup"), Password));
        Assert.Throws<VaultLockedException>(() => vault.ImportBackup(VaultPath, Password));
    }

    [Fact]
    public void Lock_zeroes_every_secret_that_was_handed_out()
    {
        var vault = NewVault(Item("Kept", 1), Item("Edited", 2), Item("Removed", 3));
        var secrets = vault.Items.Select(account => account.Secret).ToList();

        var edited = vault.Items[1];
        vault.Update(new Entry { Id = edited.Id, Title = "Edited", Secret = [9, 9, 9] });
        secrets.Add(edited.Secret);
        vault.Remove(vault.Items[2].Id);
        Assert.All(secrets, secret => Assert.Contains(secret, b => b != 0));

        vault.Lock();
        Assert.All(secrets, secret => Assert.All(secret, b => Assert.Equal(0, b)));
    }

    [Fact]
    public void Ending_a_session_destroys_its_data_key()
    {
        var key = VaultCrypto.NewDataKey();
        var items = new EntryItems();
        var format = new VaultFormat<Entry>(App, items);
        var file = format.Seal(key, new KeySlots { Password = format.Crypto.WrapWithPassword(key, Password, FastCost) }, []);
        new VaultSession<Entry>(items, key, file, []).Dispose();
        Assert.Throws<ObjectDisposedException>(() => key.Export(NSec.Cryptography.KeyBlobFormat.RawSymmetricKey));
    }

    [Fact]
    public void AddRange_keeps_its_own_copy_of_each_secret()
    {
        var mine = Item("A", 1);
        var expected = mine.Secret.ToArray();
        var vault = NewVault(mine);

        Array.Clear(mine.Secret);
        mine.Title = "changed";
        Assert.Equal(expected, vault.Items[0].Secret);
        Assert.Equal("A", vault.Items[0].Title);

        vault.Lock();
        var theirs = Item("B", 2);
        Reopen().AddRange([theirs]);
        Assert.Equal(Item("B", 2).Secret, theirs.Secret);
    }

    [Fact]
    public void AddRange_skips_what_the_app_calls_the_same()
    {
        var vault = NewVault(Item("A", 1));
        Entry Variant(Action<Entry> change)
        {
            var account = Item("A", 1);
            change(account);
            return account;
        }

        var result = vault.AddRange(
        [
            Variant(a => a.Title = "Renamed"),
            Variant(a => a.Kind = EntryKind.Locked),
            Variant(a => a.Secret[0] ^= 1),
            Variant(a => a.Kind = EntryKind.Locked)
        ]);

        Assert.Equal(new ImportResult(2, 2), result);
        Assert.Equal(3, Reopen().Items.Count);
    }

    // Locking waits for running work, so a hostile file must not be able to keep the vault open for long.
    [Fact]
    public void AddRange_does_not_compare_everything_with_everything()
    {
        var items = new EntryItems();
        using var vault = new Vault<Entry>(App, Dir, items, FastCost);
        vault.Create(Password);
        var many = Enumerable.Range(0, 3000).Select(i => new Entry { Title = "Same", Secret = BitConverter.GetBytes(i) }).ToList();
        Assert.Equal(new ImportResult(3000, 0), vault.AddRange(many));
        Assert.Equal(new ImportResult(0, 3000), vault.AddRange(many));
        Assert.InRange(items.Comparisons, 3000, 3100);
    }

    [Fact]
    public void Get_gives_the_item_as_it_is_now()
    {
        var vault = NewVault(Item("A", 1), Item("B", 2));
        var (a, b) = (vault.Items[0].Id, vault.Items[1].Id);
        Assert.Equal("B", vault.Get(b)!.Title);
        Assert.Null(vault.Get(Guid.NewGuid()));
        vault.Remove(a);
        Assert.Null(vault.Get(a));
        vault.Lock();
        Assert.Null(vault.Get(b));
        vault.Unlock(Password);
        Assert.Equal(Item("B", 2).Secret, vault.Get(b)!.Secret);
    }

    // Reading refuses a bigger file, so writing one would lock the user out.
    [Fact]
    public void A_vault_never_grows_too_big_to_open_again()
    {
        var vault = NewVault(Item("A", 1));
        var before = DiskBytes;
        var huge = Item("B", 2);
        huge.Note = new string('x', VaultFormat.MaxFileSize * 3 / 4);
        Assert.Contains("full", Assert.Throws<IOException>(() => vault.AddRange([huge])).Message);
        Assert.Equal(before, DiskBytes);
        Assert.Equal("A", Assert.Single(vault.Items).Title);
        Assert.Equal("A", Assert.Single(Reopen().Items).Title);
    }

    [Fact]
    public void AddRange_replaces_colliding_and_empty_ids()
    {
        var first = Item("A", 1);
        var collides = Item("B", 2);
        collides.Id = first.Id;
        var empty = Item("C", 3);
        empty.Id = Guid.Empty;
        var vault = NewVault(first, collides, empty);

        Assert.Equal(first.Id, vault.Items[0].Id);
        Assert.Equal(3, vault.Items.Select(account => account.Id).Distinct().Count());
        Assert.DoesNotContain(vault.Items, account => account.Id == Guid.Empty);
        Assert.Equal(first.Id, collides.Id);
    }

    [Fact]
    public void Adding_only_duplicates_does_not_touch_the_file()
    {
        var vault = NewVault(Item("A", 1));
        var before = DiskBytes;
        Assert.Equal(new ImportResult(0, 1), vault.AddRange([Item("A", 1)]));
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void Update_changes_the_live_object_and_persists()
    {
        var vault = NewVault(Item("A", 1), Item("B", 2));
        var live = vault.Items[0];
        byte[] secret = [7, 7, 7, 7];
        vault.Update(new Entry { Id = live.Id, Title = "New", Note = "me", Secret = secret });

        Assert.Same(live, vault.Items[0]);
        Assert.Equal("New", live.Title);
        Assert.NotSame(secret, live.Secret);
        Assert.Equal(Describe(vault.Items), Describe(Reopen().Items));
    }

    [Fact]
    public void Update_accepts_the_live_object_itself()
    {
        var vault = NewVault(Item("A", 1));
        vault.Items[0].Note = "renamed";
        vault.Update(vault.Items[0]);
        Assert.Equal("renamed", Reopen().Items[0].Note);
        Assert.Equal(Item("A", 1).Secret, vault.Items[0].Secret);
    }

    [Fact]
    public void Remove_and_move_persist_the_new_order()
    {
        var vault = NewVault(Item("A", 1), Item("B", 2), Item("C", 3), Item("D", 4));
        string Order(Vault<Entry> service) => string.Concat(service.Items.Select(account => account.Title));
        Guid Id(string issuer) => vault.Items.Single(account => account.Title == issuer).Id;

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
        var vault = NewVault(Item("A", 1));
        var removed = vault.Items[0];
        vault.Remove(removed.Id);
        vault.AddRange([removed]);
        Assert.Equal(Item("A", 1).Secret, Reopen().Items[0].Secret);
    }

    [Fact]
    public void Unknown_ids_are_refused()
    {
        var vault = NewVault(Item("A", 1));
        Assert.Throws<KeyNotFoundException>(() => vault.Update(Item("B", 2)));
        Assert.Throws<KeyNotFoundException>(() => vault.Remove(Guid.NewGuid()));
        Assert.Throws<KeyNotFoundException>(() => vault.Move(Guid.NewGuid(), 0));
    }

    [Fact]
    public void Items_that_could_not_be_read_back_are_never_saved()
    {
        var vault = NewVault(Item("A", 1));
        var before = DiskBytes;
        Entry Broken(Action<Entry> change)
        {
            var account = Item("B", 2);
            change(account);
            return account;
        }

        Assert.All(
            new[]
            {
                Broken(a => a.Secret = []), Broken(a => a.Secret = null!), Broken(a => a.Rank = -1), Broken(a => a.Title = null!), Broken(a => a.Kind = (EntryKind)9)
            },
            account =>
            {
                Assert.Throws<ArgumentException>(() => vault.AddRange([Item("Good", 3), account]));
                account.Id = vault.Items[0].Id;
                Assert.Throws<ArgumentException>(() => vault.Update(account));
            });

        Assert.Equal("A", Assert.Single(vault.Items).Title);
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void ChangePassword_invalidates_the_old_password_quick_unlock_and_data_key()
    {
        var signature = new byte[256];
        Random.Shared.NextBytes(signature);
        var vault = NewVault(Item("A", 1));
        vault.EnableQuickUnlock(QuickUnlock.NewChallenge(), signature);
        var before = ParseJson(DiskBytes);

        vault.ChangePassword(Password, OtherPassword);

        Assert.False(vault.HasQuickUnlock);
        Assert.Equal(["data.vault"], Directory.GetFileSystemEntries(Dir).Select(Path.GetFileName));
        var fresh = NewService();
        Assert.False(fresh.HasQuickUnlock);
        Assert.Throws<WrongPasswordException>(() => fresh.Unlock(Password));
        Assert.Throws<InvalidOperationException>(() => fresh.UnlockWithSignature(signature));
        Assert.Equal(Describe(vault.Items), Describe(Reopen(OtherPassword).Items));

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
        var vault = NewVault(Item("A", 1));
        vault.ChangePassword(Password, OtherPassword);
        vault.AddRange([Item("B", 2)]);
        vault.EnableQuickUnlock(QuickUnlock.NewChallenge(), new byte[256]);
        Assert.Equal(2, Reopen(OtherPassword).Items.Count);
    }

    [Fact]
    public void ChangePassword_checks_the_current_password()
    {
        var vault = NewVault(Item("A", 1));
        var before = DiskBytes;
        Assert.Throws<WrongPasswordException>(() => vault.ChangePassword("not the password", OtherPassword));
        Assert.Equal(before, DiskBytes);
    }

    [Fact]
    public void Unlocking_an_open_vault_with_a_wrong_password_keeps_it_open()
    {
        var vault = NewVault(Item("A", 1));
        Assert.Throws<WrongPasswordException>(() => vault.Unlock(OtherPassword));
        Assert.Equal(Item("A", 1).Secret, vault.Items[0].Secret);
    }
}
