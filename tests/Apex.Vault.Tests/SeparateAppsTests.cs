namespace Apex.Vault.Tests;

// Apps of the suite share this module but must never be able to open each other's files.
public sealed class SeparateAppsTests : VaultTestBase
{
    private Vault<Entry> OtherApp() => new("OtherApp", Dir, new EntryItems(), FastCost);

    [Fact]
    public void Another_app_refuses_the_file()
    {
        NewVault(Item("A", 1)).Lock();
        using var other = OtherApp();
        Assert.Equal("This file is damaged or isn't an OtherApp vault.", Assert.Throws<VaultCorruptException>(() => other.Unlock(Password)).Message);
    }

    [Fact]
    public void Renaming_the_app_in_the_file_does_not_help()
    {
        using var phrase = RecoveryPhrase.Create();
        var signature = Enumerable.Repeat((byte)7, 256).ToArray();
        var mine = NewVault(Item("A", 1));
        mine.EnableQuickUnlock(QuickUnlock.NewChallenge(), signature);
        mine.SetRecoveryPhrase(phrase);
        mine.Lock();
        var json = ParseJson(DiskBytes);
        json["app"] = "OtherApp";
        WriteJson(json);

        using var other = OtherApp();
        Assert.Throws<WrongPasswordException>(() => other.Unlock(Password));
        Assert.Throws<WrongPasswordException>(() => other.UnlockWithSignature(signature));
        Assert.Throws<WrongRecoveryPhraseException>(() => other.Recover(phrase, OtherPassword));
    }

    [Fact]
    public void A_version_1_file_is_damaged_for_an_app_that_never_wrote_one()
    {
        File.WriteAllText(VaultPath, """{"App":"TestApp","Version":1}""");
        var vault = NewService();
        Assert.False(Assert.Throws<VaultCorruptException>(() => vault.Unlock(Password)).NeedsUpdate);
        Assert.Throws<VaultCorruptException>(() => vault.VerifyPassword(Password));
        Assert.False(vault.HasQuickUnlock);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void An_app_needs_a_name(string name) => Assert.Throws<ArgumentException>(() => new Vault<Entry>(name, Dir, new EntryItems()));
}
