using Apex.Otp;
using Apex.Vault;

namespace ApexAuth.Core.Tests;

public sealed class AccountVaultTests : AccountVaultTestBase
{
    [Fact]
    public void The_name_and_place_of_real_vaults_never_change()
    {
        Assert.Equal("ApexAuth", AccountVault.App);
        using var vault = AccountVault.In(Dir);
        Assert.Equal(Path.Combine(Dir, "data.vault"), vault.VaultPath);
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

        Assert.Equal(Describe(accounts), Describe(vault.Items));
        Assert.Equal(Describe(accounts), Describe(Reopen().Items));
    }

    // Written once by this implementation. If one stops opening, existing vaults have stopped opening.
    [Theory]
    [InlineData(GoldenVault.JsonV2)]
    [InlineData(GoldenVault.JsonV3)]
    public void A_stored_file_still_opens(string json)
    {
        File.WriteAllText(VaultPath, json);
        var vault = NewService();
        vault.Unlock(GoldenVault.Password);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Items));
        vault.Lock();
        vault.UnlockWithSignature(GoldenVault.Signature);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Items));
    }

    [Fact]
    public void A_stored_v3_file_still_opens_with_its_phrase()
    {
        File.WriteAllText(VaultPath, GoldenVault.JsonV3);
        using var phrase = RecoveryPhrase.Parse(GoldenVault.Phrase);
        var vault = NewService();
        vault.Recover(phrase, OtherPassword);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Items));
    }

    [Fact]
    public void A_v2_file_becomes_v3_on_its_next_save_and_opens_the_same_ways()
    {
        using var phrase = RecoveryPhrase.Create();
        File.WriteAllText(VaultPath, GoldenVault.JsonV2);
        var vault = NewService();
        Assert.True(vault.HasQuickUnlock);
        Assert.False(vault.HasRecoveryPhrase);
        vault.Unlock(GoldenVault.Password);
        Assert.Equal(2, (int)ParseJson(DiskBytes)["version"]!);

        vault.SetRecoveryPhrase(phrase);
        Assert.Equal(3, (int)ParseJson(DiskBytes)["version"]!);
        Assert.Equal(GoldenVault.Accounts, Describe(Reopen(GoldenVault.Password).Items));
        vault.UnlockWithSignature(GoldenVault.Signature);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Items));
        vault.Lock();
        vault.Recover(phrase, OtherPassword);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Items));
    }

    [Fact]
    public void A_v2_backup_still_imports()
    {
        var backup = Path.Combine(Dir, "backup");
        File.WriteAllText(backup, GoldenVault.JsonV2);
        var vault = NewVault();
        Assert.False(vault.BackupHasRecoveryPhrase(backup));
        Assert.Equal(new ImportResult(2, 0), vault.ImportBackup(backup, GoldenVault.Password));
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Items));
    }

    [Fact]
    public void The_same_secret_with_other_settings_is_another_account()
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
        Assert.Equal(6, Reopen().Items.Count);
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
                Broken(a => a.Period = 0), Broken(a => a.Period = 301), Broken(a => a.Counter = -1), Broken(a => a.Issuer = null!), Broken(a => a.Name = null!),
                Broken(a => a.Type = (OtpType)9), Broken(a => a.Algorithm = (OtpHash)9)
            },
            account =>
            {
                Assert.Throws<ArgumentException>(() => vault.AddRange([Totp("Good", 3), account]));
                account.Id = vault.Items[0].Id;
                Assert.Throws<ArgumentException>(() => vault.Update(account));
            });

        Assert.Equal("A", Assert.Single(vault.Items).Issuer);
        Assert.Equal(before, DiskBytes);
    }

    // An account that can be stored but not shown would keep the user out of all their codes.
    [Theory]
    [InlineData(OtpType.Totp)]
    [InlineData(OtpType.Hotp)]
    public void Every_account_the_vault_accepts_can_make_a_code(OtpType type)
    {
        var items = new AccountItems();
        foreach (var digits in Enumerable.Range(-1, 12))
            foreach (var period in new[] { int.MinValue, -1, 0, 1, 2, 30, 299, 300, 301, int.MaxValue })
                foreach (var counter in new[] { -1, 0, long.MaxValue })
                {
                    var account = new Account { Issuer = "A", Secret = [1, 2, 3], Type = type, Digits = digits, Period = period, Counter = counter };
                    try { items.Validate(account); }
                    catch (ArgumentException) { continue; }
                    Assert.Equal(digits, OtpGenerator.Generate(account, DateTimeOffset.UnixEpoch.AddDays(20000)).Length);
                    Assert.InRange(OtpGenerator.RemainingFraction(account, DateTimeOffset.UnixEpoch.AddDays(20000)), 0, 1);
                }
    }

    [Fact]
    public void NextHotpCode_returns_the_code_for_the_incremented_counter()
    {
        var account = Hotp("RFC 4226", 1);
        account.Secret = "12345678901234567890"u8.ToArray();
        var vault = NewVault(account);
        var live = vault.Items[0];

        Assert.Equal(["287082", "359152", "969429"], new[] { vault.NextHotpCode(live.Id), vault.NextHotpCode(live.Id), vault.NextHotpCode(live.Id) });
        Assert.Same(live, vault.Items[0]);
        Assert.Equal(3, live.Counter);
        Assert.Equal(Describe(vault.Items), Describe(Reopen().Items));
    }

    [Fact]
    public void NextHotpCode_refuses_what_it_cannot_do()
    {
        var vault = NewVault(Hotp("H", 1, counter: long.MaxValue), Totp("T", 2));
        Assert.Throws<OverflowException>(() => vault.NextHotpCode(vault.Items[0].Id));
        Assert.Equal(long.MaxValue, vault.Items[0].Counter);
        Assert.Throws<InvalidOperationException>(() => vault.NextHotpCode(vault.Items[1].Id));
        Assert.Throws<KeyNotFoundException>(() => vault.NextHotpCode(Guid.NewGuid()));
        var id = vault.Items[0].Id;
        vault.Lock();
        Assert.Throws<VaultLockedException>(() => vault.NextHotpCode(id));
    }

    [Fact]
    public void A_counter_that_could_not_be_saved_does_not_move()
    {
        var vault = NewVault(Hotp("H", 1, counter: 7));
        using (BlockReplace())
            Assert.ThrowsAny<SystemException>(() => vault.NextHotpCode(vault.Items[0].Id));
        Assert.Equal(7, vault.Items[0].Counter);
        vault.NextHotpCode(vault.Items[0].Id);
        Assert.Equal(8, Reopen().Items[0].Counter);
    }
}
