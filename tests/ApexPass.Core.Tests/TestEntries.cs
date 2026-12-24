using System.Text;

namespace ApexPass.Core.Tests;

// Made-up entries. Every call returns new objects.
internal static class TestEntries
{
    public static readonly DateTime Time = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    public static Entry Login(string title = "Example", string password = "not-a-real-password") => new()
    {
        Kind = EntryKind.Login,
        Title = title,
        Folder = "Work",
        Favourite = true,
        Notes = Utf8("Line 1\nLine 2"),
        User = "test@example.com",
        Password = Utf8(password),
        Websites = ["https://example.com/login", "example.org"],
        OldPasswords = [new() { Password = Utf8("older-fake"), ReplacedUtc = Time.AddDays(-1) }, new() { Password = Utf8("oldest-fake"), ReplacedUtc = Time.AddDays(-2) }],
        PasswordChangedUtc = Time.AddDays(-1),
        CreatedUtc = Time.AddDays(-3),
        ChangedUtc = Time
    };

    public static Entry Card(string title = "Test card") => new()
    {
        Kind = EntryKind.Card,
        Title = title,
        Notes = Utf8("PIN is not here"),
        Holder = "Test Person",
        CardNumber = Utf8("4111111111111111"),
        SecurityCode = Utf8("123"),
        Expiry = "04/29",
        PasswordChangedUtc = Time,
        CreatedUtc = Time,
        ChangedUtc = Time
    };

    public static Entry Note(string title = "Note") => new()
    {
        Kind = EntryKind.Note, Title = title, Folder = "Home", Notes = Utf8("Grüße 🎉"), PasswordChangedUtc = Time, CreatedUtc = Time, ChangedUtc = Time
    };

    // No field has its default value, though no real entry fills them all.
    public static Entry Full()
    {
        var (entry, card) = (Login(), Card());
        (entry.Kind, entry.Holder, entry.CardNumber, entry.SecurityCode, entry.Expiry) = (card.Kind, card.Holder, card.CardNumber, card.SecurityCode, card.Expiry);
        return entry;
    }

    public static Entry With(this Entry entry, Action<Entry> change)
    {
        change(entry);
        return entry;
    }

    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    // Every field, secrets included, in one comparable value.
    public static string Describe(params IEnumerable<Entry> entries) => string.Join('\n', entries.Select(e =>
        $"{e.Id}|{e.Kind}|{e.Title}|{e.Folder}|{e.Favourite}|{Text(e.Notes)}|{e.User}|{Text(e.Password)}|{string.Join(' ', e.Websites)}"
        + $"|{string.Join(' ', e.OldPasswords.Select(old => $"{Text(old.Password)}@{old.ReplacedUtc:O}"))}|{e.PasswordChangedUtc:O}"
        + $"|{e.Holder}|{Text(e.CardNumber)}|{Text(e.SecurityCode)}|{e.Expiry}|{e.CreatedUtc:O}|{e.ChangedUtc:O}"));

    private static string Text(byte[] secret) => Encoding.UTF8.GetString(secret).Replace("\n", "\\n", StringComparison.Ordinal);
}
