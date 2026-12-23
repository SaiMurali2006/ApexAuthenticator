using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ApexAuth.Core.Models;
using ApexAuth.Core.Tests.Vault;
using ApexAuth.Core.Vault;

namespace ApexAuth.Core.Tests.Legacy;

public sealed class LegacyVaultTests : VaultTestBase
{
    private static readonly JsonNode Expected = JsonNode.Parse(File.ReadAllBytes(Fixture("legacy-expected.json")))!;
    private static readonly string FixturePassword = (string)Expected["Password"]!;
    private static readonly string FixtureBackupPassword = (string)Expected["BackupPassword"]!;

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
    private string CopyPath(string name = "data.v1.vault") => Path.Combine(Dir, name);

    private static readonly (string Issuer, string Name, string Label, byte[] Secret)[] FixtureAccounts =
    [
        ("GitHub", "test@example.com", "GitHub: test@example.com", [.. "Hello!"u8, 0xDE, 0xAD, 0xBE, 0xEF]),
        ("", "RFC 6238", "RFC 6238", "12345678901234567890"u8.ToArray()),
        ("", "Ünïcödé 日本", "Ünïcödé 日本", "TestSecret"u8.ToArray())
    ];

    private static void AssertFixtureAccounts(IReadOnlyList<Account> accounts)
    {
        Assert.Equal(FixtureAccounts.Length, accounts.Count);
        foreach (var (actual, expected) in accounts.Zip(FixtureAccounts))
        {
            var stored = Expected["Accounts"]!.AsArray().Single(a => (string)a!["Label"]! == expected.Label)!;
            Assert.Equal((Guid)stored["Id"]!, actual.Id);
            Assert.Equal((DateTime)stored["CreatedUtc"]!, actual.CreatedUtc);
            Assert.Equal(DateTimeKind.Utc, actual.CreatedUtc.Kind);
            Assert.Equal(expected.Issuer, actual.Issuer);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Secret, actual.Secret);
            Assert.Equal((OtpType.Totp, OtpHash.Sha1, 6, 30, 0L), (actual.Type, actual.Algorithm, actual.Digits, actual.Period, actual.Counter));
        }
    }

    private void WriteLegacy(string payload) => WriteJson(LegacyVaultWriter.Write(Password, payload));

    [Theory]
    [InlineData("legacy-v1.json")]
    [InlineData("legacy-n32768.json")]
    public void The_first_unlock_upgrades_a_vault_written_by_the_old_app(string fixture)
    {
        File.Copy(Fixture(fixture), VaultPath);
        var original = DiskBytes;

        var vault = NewService();
        Assert.Equal(VaultState.Locked, vault.State);
        Assert.False(vault.HasQuickUnlock);
        vault.Unlock(FixturePassword);
        AssertFixtureAccounts(vault.Accounts);

        Assert.Equal(original, File.ReadAllBytes(CopyPath()));
        Assert.Equal(2, (int)ParseJson(DiskBytes)["version"]!);
        Assert.Equal(["data.v1.vault", "data.vault"], Directory.GetFileSystemEntries(Dir).Select(Path.GetFileName).Order());

        // The second unlock is an ordinary one.
        var upgraded = DiskBytes;
        AssertFixtureAccounts(Reopen(FixturePassword).Accounts);
        Assert.Equal(upgraded, DiskBytes);
        Assert.False(File.Exists(CopyPath("data.v1-2.vault")));
    }

    [Fact]
    public void An_existing_copy_of_an_original_is_never_overwritten()
    {
        File.WriteAllText(CopyPath(), "first");
        File.WriteAllText(CopyPath("data.v1-2.vault"), "second");
        WriteLegacy(LegacyVaultWriter.Payload(("A", "JBSWY3DP")));
        var original = DiskBytes;

        Reopen();
        Assert.Equal("first", File.ReadAllText(CopyPath()));
        Assert.Equal("second", File.ReadAllText(CopyPath("data.v1-2.vault")));
        Assert.Equal(original, File.ReadAllBytes(CopyPath("data.v1-3.vault")));
    }

    [Fact]
    public void A_wrong_password_leaves_a_v1_vault_alone()
    {
        WriteLegacy(LegacyVaultWriter.Payload(("A", "JBSWY3DP")));
        var original = DiskBytes;
        var vault = NewService();
        Assert.Throws<WrongPasswordException>(() => vault.Unlock(OtherPassword));
        Assert.False(vault.VerifyPassword(OtherPassword));
        Assert.True(vault.VerifyPassword(Password));
        AssertUntouched(original);
    }

    [Theory]
    [InlineData("JBSWY3DP!")]
    [InlineData("JBSW1")]
    [InlineData("JB=SWY")]
    [InlineData("A")]
    [InlineData("")]
    [InlineData(null)]
    public void A_secret_that_cannot_be_read_stops_the_upgrade(string? secret)
    {
        WriteLegacy(LegacyVaultWriter.Payload(("Good", "JBSWY3DP"), ("Bank", secret)));
        var original = DiskBytes;
        var error = Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
        Assert.Contains("Bank", error.Message);
        AssertUntouched(original);
    }

    [Fact]
    public void An_upgrade_that_cannot_be_saved_leaves_the_original_alone()
    {
        WriteLegacy(LegacyVaultWriter.Payload(("A", "JBSWY3DP")));
        var original = DiskBytes;
        var vault = NewService();
        using (BlockReplace()) Assert.ThrowsAny<SystemException>(() => vault.Unlock(Password));
        Assert.Equal(VaultState.Locked, vault.State);
        AssertUntouched(original);

        vault.Unlock(Password);
        Assert.Equal(original, File.ReadAllBytes(CopyPath()));
    }

    [Fact]
    public void Labels_are_split_and_sorted_and_nothing_is_dropped()
    {
        WriteLegacy(LegacyVaultWriter.Payload(
            ("zeta", "JBSWY3DP"), ("Beta: b: c", "JBSWY3DP"), ("alpha:", "JBSWY3DP"), (":gamma", "jbsw y3dp"), ("  :  ", "JBSW-Y3DP=="), (null, "JBSWY3DP")));
        Assert.Equal(
            ["|", "|  :  ", "|:gamma", "|alpha:", "Beta|b: c", "|zeta"],
            Reopen().Accounts.Select(account => $"{account.Issuer}|{account.Name}"));
        Assert.All(Reopen().Accounts, account => Assert.Equal("Hello"u8.ToArray(), account.Secret));
    }

    [Fact]
    public void Repeated_and_empty_ids_are_replaced()
    {
        var id = Guid.NewGuid();
        WriteLegacy(JsonSerializer.Serialize(new
        {
            Version = 1,
            Accounts = new[] { id, id, Guid.Empty }.Select((x, i) => new { Id = x, Label = $"{i}", Secret = "JBSWY3DP", CreatedUtc = DateTime.UtcNow })
        }));
        var accounts = Reopen().Accounts;
        Assert.Equal(id, accounts[0].Id);
        Assert.Equal(3, accounts.Select(account => account.Id).Append(Guid.Empty).Distinct().Count() - 1);
    }

    [Fact]
    public void A_backup_written_by_the_old_app_imports()
    {
        var vault = NewVault();
        Assert.Throws<WrongPasswordException>(() => vault.ImportBackup(Fixture("legacy-backup.json"), FixturePassword));
        Assert.Equal(new ImportResult(3, 0), vault.ImportBackup(Fixture("legacy-backup.json"), FixtureBackupPassword));
        AssertFixtureAccounts(vault.Accounts);
        AssertFixtureAccounts(Reopen().Accounts);
        Assert.Equal(new ImportResult(0, 3), vault.ImportBackup(Fixture("legacy-backup.json"), FixtureBackupPassword));
        Assert.False(File.Exists(CopyPath()));
    }

    [Theory]
    [InlineData("N", "0")]
    [InlineData("N", "1")]
    [InlineData("N", "3")]
    [InlineData("N", "-16")]
    [InlineData("N", "2097152")]
    [InlineData("N", "-2147483648")]
    [InlineData("N", "4294967296")]
    [InlineData("R", "0")]
    [InlineData("R", "17")]
    [InlineData("P", "0")]
    [InlineData("P", "5")]
    [InlineData("Kdf", "\"argon2id\"")]
    [InlineData("App", "\"Other\"")]
    [InlineData("Salt", "\"AAAA\"")]
    [InlineData("Salt", "null")]
    [InlineData("Token", "null")]
    [InlineData("Token", "\"AAAA\"")]
    [InlineData("Token", "\"not base64!\"")]
    public void Hostile_or_damaged_v1_envelopes_are_refused(string field, string value)
    {
        var json = LegacyVaultWriter.Write(Password, LegacyVaultWriter.Payload(("A", "JBSWY3DP")));
        json[field] = JsonNode.Parse(value);
        WriteJson(json);
        var original = DiskBytes;
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
        AssertUntouched(original);
    }

    [Fact]
    public void Scrypt_memory_is_capped_even_when_each_parameter_is_in_range()
    {
        var json = LegacyVaultWriter.Write(Password, LegacyVaultWriter.Payload(("A", "JBSWY3DP")));
        json["N"] = 1 << 20;
        json["R"] = 16;
        WriteJson(json);
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("not json")]
    [InlineData("""{"Version":1}""")]
    [InlineData("""{"Version":2,"Accounts":[]}""")]
    [InlineData("""{"Version":1,"Accounts":[null]}""")]
    [InlineData("""{"Version":1,"Accounts":[{"Label":"A","Secret":5}]}""")]
    [InlineData("""{"Version":1,"Accounts":[{"Label":"A","Secret":"\ud800"}]}""")]
    [InlineData("""{"Version":1,"Accounts":[{"Id":"nope","Label":"A","Secret":"JBSWY3DP"}]}""")]
    public void A_malformed_v1_payload_is_corrupt(string payload)
    {
        WriteLegacy(payload);
        var original = DiskBytes;
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
        AssertUntouched(original);
    }

    [Fact]
    public void An_empty_v1_vault_upgrades()
    {
        WriteLegacy("""{"Version":1,"Accounts":[]}""");
        Assert.Empty(Reopen().Accounts);
        Assert.True(File.Exists(CopyPath()));
    }

    private void AssertUntouched(byte[] original)
    {
        Assert.Equal(original, DiskBytes);
        Assert.Equal([VaultPath], Directory.GetFileSystemEntries(Dir));
    }
}
