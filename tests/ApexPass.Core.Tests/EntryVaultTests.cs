using Apex.Tests;
using Apex.Vault;
using static ApexPass.Core.Tests.TestEntries;

namespace ApexPass.Core.Tests;

public sealed class EntryVaultTests : IDisposable
{
    private const string Password = "fake password for tests";
    private const string OtherPassword = "another fake password";

    private readonly string _folder = Directory.CreateTempSubdirectory("apexpass-test-").FullName;
    private readonly List<Vault<Entry>> _vaults = [];

    public void Dispose()
    {
        foreach (var vault in _vaults) vault.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private string VaultPath => Path.Combine(_folder, "data.vault");
    private byte[] DiskBytes => File.ReadAllBytes(VaultPath);

    private Vault<Entry> Keep(Vault<Entry> vault)
    {
        _vaults.Add(vault);
        return vault;
    }

    // Starts from a stored file with a token password cost, because a real one takes about half a second each time.
    private Vault<Entry> OpenStored(string file, string password, VaultItems<Entry>? items = null)
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", file), VaultPath);
        var vault = Keep(new Vault<Entry>(EntryVault.App, _folder, items ?? new EntryItems()));
        vault.Unlock(password);
        return vault;
    }

    private Vault<Entry> NewVault(params Entry[] entries) => NewVault(new EntryItems(), entries);

    private Vault<Entry> NewVault(VaultItems<Entry> items, params Entry[] entries)
    {
        var vault = OpenStored("empty-v3.json", Password, items);
        vault.AddRange(entries);
        return vault;
    }

    private string SavedEntries()
    {
        using var vault = EntryVault.In(_folder);
        vault.Unlock(Password);
        return Describe(vault.Items);
    }

    private static List<byte[]> SecretsIn(IEnumerable<Entry> entries) => [.. entries.SelectMany(new EntryItems().SecretsOf).Where(secret => secret.Length > 0)];

    private static void AssertWiped(IReadOnlyCollection<byte[]> secrets)
    {
        Assert.NotEmpty(secrets);
        Assert.All(secrets, secret => Assert.All(secret, value => Assert.Equal(0, value)));
    }

    // Remembers the copies that the vault makes, so a test can see what became of them.
    private sealed class CopyRecorder : VaultItems<Entry>
    {
        private readonly EntryItems _items = new();
        public List<Entry> Copies { get; } = [];

        public override string ListName => _items.ListName;
        public override Guid IdOf(Entry entry) => _items.IdOf(entry);
        public override IEnumerable<byte[]> SecretsOf(Entry entry) => _items.SecretsOf(entry);
        public override void Assign(Entry target, Entry source) => _items.Assign(target, source);
        public override void Validate(Entry entry) => _items.Validate(entry);
        public override bool AreSame(Entry a, Entry b) => _items.AreSame(a, b);
        public override int HashOf(Entry entry) => _items.HashOf(entry);

        public override Entry Copy(Entry entry, Guid id)
        {
            var copy = _items.Copy(entry, id);
            Copies.Add(copy);
            return copy;
        }
    }

    // Files

    [Fact]
    public void The_name_and_place_of_real_vaults_never_change()
    {
        Assert.Equal("ApexPass", EntryVault.App);
        using var vault = EntryVault.In(_folder);
        Assert.Equal(VaultPath, vault.VaultPath);
    }

    // Written once by this implementation. If it stops opening, real vaults have stopped opening. Never regenerate it to make this pass.
    [Fact]
    public void The_stored_file_always_opens()
    {
        const string Golden = """
            11111111-1111-1111-1111-111111111111|Login|Example|Work|True|Line 1\nLine 2|test@example.com|not-a-real-password|https://example.com/login example.org|older-fake@2026-01-01T03:04:05.0000000Z oldest-fake@2025-12-31T03:04:05.0000000Z|2026-01-01T03:04:05.0000000Z|||||2025-12-30T03:04:05.0000000Z|2026-01-02T03:04:05.0000000Z
            22222222-2222-2222-2222-222222222222|Card|Ünïcödé 日本||False||||||2026-01-02T03:04:05.0000000Z|Test Person|4111111111111111|123|04/29|2026-01-02T03:04:05.0000000Z|2026-01-02T03:04:05.0000000Z
            33333333-3333-3333-3333-333333333333|Note|Note|Home|False|Grüße 🎉|||||2026-01-02T03:04:05.0000000Z|||||2026-01-02T03:04:05.0000000Z|2026-01-02T03:04:05.0000000Z
            """;
        var expected = Golden.ReplaceLineEndings("\n");
        var vault = OpenStored("golden-v3.json", "fake golden password");
        Assert.Equal(expected, Describe(vault.Items));

        vault.Lock();
        vault.UnlockWithSignature([.. Enumerable.Range(0, 256).Select(i => (byte)i)]);
        Assert.Equal(expected, Describe(vault.Items));

        vault.Lock();
        using var phrase = RecoveryPhrase.Parse(string.Join(' ', Enumerable.Repeat("abandon", 11).Append("about")));
        vault.Recover(phrase, OtherPassword);
        Assert.Equal(expected, Describe(vault.Items));
    }

    [Fact]
    public void Entries_survive_a_real_vault_and_its_backup()
    {
        Entry[] entries = [Login(), Card(), Note(), Full(), new() { Title = "Ünïcödé \"日本\" \\ </script>", Password = Utf8("\t\u0001\"é🎉") }, new() { Kind = EntryKind.Card, Title = "Empty" }];
        var vault = Keep(EntryVault.In(_folder));
        vault.Create(Password);
        Assert.Equal(new ImportResult(6, 0), vault.AddRange(entries));
        Assert.Equal(Describe(entries), Describe(vault.Items));
        Assert.Equal(Describe(entries), SavedEntries());
        Assert.DoesNotContain("not-a-real-password", File.ReadAllText(VaultPath));

        var backup = Path.Combine(_folder, "backup");
        vault.ExportBackup(backup, OtherPassword);
        Assert.Equal(new ImportResult(0, 6), vault.ImportBackup(backup, OtherPassword));
        // Changed since the backup, so the old state comes back next to it.
        vault.Update(EntryForm.Read(EntryForm.Edit(vault.Items[0]) with { Password = "changed-fake" }, vault.Items[0], Time).Entry!);
        vault.Remove(entries[1].Id);
        Assert.Equal(new ImportResult(2, 4), vault.ImportBackup(backup, OtherPassword));
        Assert.Equal(["Example", "Test card"], vault.Items.TakeLast(2).Select(entry => entry.Title));
        Assert.Equal("not-a-real-password"u8, vault.Items[^2].Password);
        Assert.Equal(vault.Count, vault.Items.Select(entry => entry.Id).Distinct().Count());
    }

    [Fact]
    public void The_largest_entry_allowed_can_be_saved_and_read_back()
    {
        var entry = EntryItemsTests.AtTheLimits();
        NewVault(entry);
        Assert.Equal(Describe(entry), SavedEntries());
    }

    [Fact]
    public void Duplicates_are_skipped_also_within_one_import()
    {
        var vault = NewVault(Login(), Card());
        Assert.Equal(new ImportResult(2, 3), vault.AddRange([Login(), Note(), Card(), Note(), Login("Other")]));
        Assert.Equal(["Example", "Test card", "Note", "Other"], vault.Items.Select(entry => entry.Title));
    }

    [Theory]
    [MemberData(nameof(EntryItemsTests.BrokenNames), MemberType = typeof(EntryItemsTests))]
    public void One_unusable_entry_saves_nothing(string name)
    {
        var vault = NewVault(Login());
        var (memory, disk) = (Describe(vault.Items), DiskBytes);
        var broken = Full().With(EntryItemsTests.Broken[name]);
        Assert.Throws<ArgumentException>(() => vault.AddRange([Note(), broken]));
        broken.Id = vault.Items[0].Id;
        Assert.Throws<ArgumentException>(() => vault.Update(broken));
        Assert.Equal(memory, Describe(vault.Items));
        Assert.Equal(disk, DiskBytes);
    }

    // Secrets

    [Fact]
    public void The_vault_and_its_callers_share_nothing()
    {
        var login = Login();
        var vault = NewVault(login);
        var form = EntryForm.Read(EntryForm.Edit(vault.Items[0]) with { Password = "changed-fake" }, vault.Items[0], Time);
        vault.Update(form.Entry!);
        var expected = Describe(vault.Items);
        Assert.Contains("changed-fake", expected);

        form.Clear();
        form.Entry!.Websites.Clear();
        form.Entry.OldPasswords.Clear();
        foreach (var secret in SecretsIn([login])) Array.Clear(secret);
        login.Websites.Clear();
        login.OldPasswords.Clear();
        Assert.Equal(expected, Describe(vault.Items));
        Assert.Equal(expected, SavedEntries());
    }

    [Fact]
    public void Locking_wipes_every_secret()
    {
        var vault = NewVault(Login(), Card(), Note(), Full());
        var secrets = SecretsIn(vault.Items);
        Assert.Equal(4 + 3 + 1 + 6, secrets.Count);
        vault.Lock();
        AssertWiped(secrets);

        vault.Unlock(Password);
        secrets = SecretsIn(vault.Items);
        vault.Lock();
        AssertWiped(secrets);
    }

    // A replaced or removed secret may still be on its way to the clipboard or back into the vault, so it lives until the lock.
    [Fact]
    public void Locking_also_wipes_what_was_replaced_or_removed()
    {
        var vault = NewVault(Login(), Full(), Note());
        var (live, before) = (vault.Items[0], Describe(vault.Items[0]));
        var secrets = SecretsIn(vault.Items);
        var removed = vault.Items[1];
        var removedBefore = Describe(removed);

        vault.Update(new Entry { Id = live.Id, Title = "Emptied" });
        Assert.Same(live, vault.Items[0]);
        Assert.Empty(SecretsIn([live]));
        vault.Update(Login(password: "changed-fake").With(e => e.Id = live.Id));
        secrets.AddRange(SecretsIn([live]));
        vault.Remove(removed.Id);
        Assert.Equal(removedBefore, Describe(removed));

        // Undo works until then.
        vault.AddRange([removed]);
        Assert.Equal(removedBefore, Describe(vault.Items[^1]));
        secrets.AddRange(SecretsIn(vault.Items));
        Assert.NotEqual(before, Describe(live));

        vault.Lock();
        AssertWiped(secrets);
    }

    [Fact]
    public void A_failed_save_changes_nothing_and_wipes_the_copies()
    {
        var items = new CopyRecorder();
        var vault = NewVault(items, Login(), Card());
        var (memory, disk) = (Describe(vault.Items), DiskBytes);
        items.Copies.Clear();
        Entry[] mine = [Full(), Login("Changed", "changed-fake").With(e => e.Id = vault.Items[0].Id)];
        var mineBefore = Describe(mine);

        using (Blocked.Replace(VaultPath))
        {
            Assert.ThrowsAny<SystemException>(() => vault.AddRange([mine[0]]));
            Assert.ThrowsAny<SystemException>(() => vault.Update(mine[1]));
            Assert.ThrowsAny<SystemException>(() => vault.Remove(vault.Items[0].Id));
        }

        Assert.Equal(2, items.Copies.Count);
        AssertWiped(SecretsIn(items.Copies));
        Assert.Equal(mineBefore, Describe(mine));
        Assert.Equal(memory, Describe(vault.Items));
        Assert.Equal(disk, DiskBytes);

        vault.Update(mine[1]);
        Assert.Equal(Describe(vault.Items), SavedEntries());
    }

    [Fact]
    public void An_entry_changed_in_place_goes_back_when_saving_fails()
    {
        var vault = NewVault(Login(), Card());
        var (memory, live) = (Describe(vault.Items), vault.Items[0]);
        live.Title = "Changed";
        live.Password = Utf8("changed-fake");
        live.Websites.Clear();
        live.OldPasswords.RemoveAt(0);
        live.OldPasswords[0].Password = [];
        using (Blocked.Replace(VaultPath)) Assert.ThrowsAny<SystemException>(() => vault.Update(live));

        Assert.Same(live, vault.Items[0]);
        Assert.Equal(memory, Describe(vault.Items));
        var secrets = SecretsIn(vault.Items);
        vault.Lock();
        AssertWiped(secrets);
    }

    [Fact]
    public void A_favourite_changes_nothing_else()
    {
        var vault = NewVault(Card(), Login());
        var (memory, live) = (Describe(vault.Items), vault.Items[0]);

        vault.SetFavourite(live.Id, true);
        Assert.True(live.Favourite);
        Assert.Equal(Describe(vault.Items), SavedEntries());

        vault.SetFavourite(live.Id, false);
        Assert.Equal(memory, Describe(vault.Items));
        Assert.Throws<KeyNotFoundException>(() => vault.SetFavourite(Guid.NewGuid(), true));

        vault.Lock();
        Assert.Throws<VaultLockedException>(() => vault.SetFavourite(live.Id, true));
    }

    [Fact]
    public void One_unusable_entry_leaves_no_copies_of_the_others()
    {
        var items = new CopyRecorder();
        var vault = NewVault(items);
        Assert.Throws<ArgumentException>(() => vault.AddRange([Login(), Full(), new Entry()]));
        Assert.Equal(2, items.Copies.Count);
        AssertWiped(SecretsIn(items.Copies));
    }
}
