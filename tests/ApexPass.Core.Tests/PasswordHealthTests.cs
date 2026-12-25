using System.Text;
using Apex.Vault;

namespace ApexPass.Core.Tests;

public sealed class PasswordHealthTests
{
    private const string Strong = "vK9#mQ2xTz7&pLw4";

    private static readonly DateTime Now = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);

    private static Entry Login(string title, string password, DateTime? changed = null, string user = "") =>
        new() { Title = title, User = user, Password = Encoding.UTF8.GetBytes(password), PasswordChangedUtc = changed ?? Now };

    private static IEnumerable<string> Titles(IEnumerable<Entry> entries) => entries.Select(entry => entry.Title);

    [Fact]
    public void Only_logins_with_a_password_are_checked()
    {
        var report = PasswordHealth.Check(
        [
            Login("Empty", "", DateTime.UnixEpoch),
            new Entry { Kind = EntryKind.Note, Title = "Note", Password = "123456"u8.ToArray(), PasswordChangedUtc = DateTime.UnixEpoch },
            new Entry { Kind = EntryKind.Card, Title = "Card", SecurityCode = "123"u8.ToArray(), PasswordChangedUtc = DateTime.UnixEpoch },
            Login("Shop", Strong)
        ], Now);
        Assert.Equal(1, report.Checked);
        Assert.Empty(report.Weak);
        Assert.Empty(report.Reused);
        Assert.Empty(report.Old);
        Assert.Equal(0, PasswordHealth.Check([], Now).Checked);
    }

    // The same rating as everywhere else in the family, so the bar in the editor and this list never disagree.
    [Theory]
    [InlineData("123456")]
    [InlineData("Password2024!")]
    [InlineData("short7#Q")]
    [InlineData("harbor-violet-notice")]
    [InlineData("grün-Löffel-2-Äpfel-日本")]
    [InlineData(Strong)]
    public void Weak_is_everything_below_good(string password) =>
        Assert.Equal(PasswordStrength.Evaluate(password).Level < StrengthLevel.Good, PasswordHealth.Check([Login("Shop", password)], Now).Weak.Count == 1);

    [Fact]
    public void The_same_password_in_several_entries_is_grouped_with_the_biggest_group_first()
    {
        var report = PasswordHealth.Check(
        [
            Login("Zoo", Strong + "1"), Login("Mail", Strong + "2"), Login("Bank", Strong + "2"), Login("Shop", Strong + "3"),
            Login("Forum", Strong + "1"), Login("Game", Strong + "4"), Login("Alarm", Strong + "4"), Login("Garden", Strong + "1"),
            Login("Other case", Strong.ToLowerInvariant() + "1")
        ], Now);
        Assert.Equal([["Forum", "Garden", "Zoo"], ["Alarm", "Game"], ["Bank", "Mail"]], report.Reused.Select(Titles));
        Assert.Equal(9, report.Checked);
    }

    [Fact]
    public void Passwords_that_only_look_the_same_are_different()
    {
        // One character, and the same letter with a separate accent.
        Assert.Empty(PasswordHealth.Check([Login("A", "caf\u00e9" + Strong), Login("B", "cafe\u0301" + Strong)], Now).Reused);
        // Not valid UTF-8, which would become the same text.
        Assert.Empty(PasswordHealth.Check([new Entry { Password = [0xFF] }, new Entry { Password = [0xFE] }], Now).Reused);
    }

    [Fact]
    public void Old_means_more_than_two_years()
    {
        var limit = Now.AddYears(-2);
        var report = PasswordHealth.Check([Login("Exactly", Strong + "1", limit), Login("Older", Strong + "2", limit.AddSeconds(-1)), Login("Ancient", Strong + "3", DateTime.UnixEpoch), Login("Unknown", Strong + "4", default(DateTime))], Now);
        Assert.Equal(["Ancient", "Older"], Titles(report.Old));
        Assert.Equal(1, report.UnknownAge);
    }

    [Fact]
    public void An_unknown_age_is_neither_old_nor_recent()
    {
        Entry Known(int i) => Login($"Known {i}", Strong + i);
        Entry Unknown(int i) => Login($"Unknown {i}", Strong + "x" + i, default(DateTime));
        static string Said(params Entry[] entries) => PasswordHealth.Check(entries, Now) is var report && report.NothingToFix ? $"{report.AllClear} {report.AgeNote}".TrimEnd() : "";

        Assert.Equal("There are no passwords in your list yet.", Said());
        Assert.Equal("Your password is strong and recent.", Said(Known(1)));
        Assert.Equal("Your password is strong. The age of 1 password is unknown, because the file it came from has no dates.", Said(Unknown(1)));
        Assert.Equal("All 2 passwords are strong, different and recent.", Said(Known(1), Known(2)));
        Assert.Equal("All 3 passwords are strong and different. The age of 2 passwords is unknown, because the file they came from has no dates.", Said(Known(1), Unknown(1), Unknown(2)));

        Assert.False(PasswordHealth.Check([Login("Weak", "123456", default(DateTime))], Now).NothingToFix);
        Assert.False(PasswordHealth.Check([Unknown(1), Unknown(1)], Now).NothingToFix);
        Assert.False(PasswordHealth.Check([Login("Old", Strong, DateTime.UnixEpoch)], Now).NothingToFix);
    }

    [Fact]
    public void An_unknown_age_stays_unknown_in_the_vault()
    {
        var folder = Directory.CreateTempSubdirectory("apexpass-test-").FullName;
        try
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "empty-v3.json"), Path.Combine(folder, "data.vault"));
            using (var vault = EntryVault.In(folder))
            {
                vault.Unlock("fake password for tests");
                vault.AddRange(EntryImport.Read(Encoding.UTF8.GetBytes($"name,url,username,password\nShop,https://a.example,ada,{Strong}")).Entries);
            }
            using var reopened = EntryVault.In(folder);
            reopened.Unlock("fake password for tests");
            var report = PasswordHealth.Check([.. reopened.Items], Now);
            Assert.Equal((1, 0, 1), (report.UnknownAge, report.Old.Count, report.Checked));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Every_list_is_ordered_by_title_whatever_order_the_entries_come_in()
    {
        var entries = new[] { "beta", "Alpha", "gamma", "Delta", "Alpha", "alpha" }.Select((title, i) => Login(title, "123456", DateTime.UnixEpoch, $"user{i % 3}")).ToList();
        var expected = PasswordHealth.Check(entries, Now);
        Assert.Equal(["alpha", "alpha", "alpha", "beta", "delta", "gamma"], Titles(expected.Weak).Select(title => title.ToLowerInvariant()));

        for (var round = 0; round < 20; round++)
        {
            var report = PasswordHealth.Check(entries.Shuffle().ToList(), Now);
            Assert.Equal(expected.Weak, report.Weak);
            Assert.Equal(expected.Old, report.Old);
            Assert.Equal(expected.Reused, report.Reused);
        }
    }

    [Fact]
    public void Nothing_is_changed()
    {
        var entry = Login("Shop", "123456", DateTime.UnixEpoch);
        PasswordHealth.Check([entry, entry], Now);
        Assert.Equal("123456"u8, entry.Password);
    }

    // In Release this takes well under a second. The wide margin is for debug builds on slow machines.
    [Fact]
    public void A_big_vault_does_not_take_long()
    {
        var entries = Enumerable.Range(0, 5000).Select(i => Login($"Site {i}", PasswordGenerator.Create(new GeneratorOptions { Words = i % 2 == 0, WordCount = 4 + i % 5, Length = 10 + i % 30 }))).ToList();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(5000, PasswordHealth.Check(entries, Now).Checked);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"It took {watch.Elapsed}.");
    }
}
