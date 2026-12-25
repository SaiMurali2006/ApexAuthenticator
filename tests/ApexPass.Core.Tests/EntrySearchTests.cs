using System.Diagnostics;
using System.Globalization;
using static ApexPass.Core.Tests.TestEntries;

namespace ApexPass.Core.Tests;

public sealed class EntrySearchTests : IDisposable
{
    private readonly CultureInfo _before = CultureInfo.CurrentCulture;

    public EntrySearchTests() => CultureInfo.CurrentCulture = new CultureInfo("de-AT");

    public void Dispose() => CultureInfo.CurrentCulture = _before;

    private static readonly EntryFilter Everything = new();

    private static readonly Entry Cafe = new()
    {
        Title = "Café Zürich", User = "jane@example.com", Websites = ["https://first.example", "shop.example.org"], Folder = "Essen & Trinken", Holder = "Jane Doe",
        Notes = Utf8("hidden"), Password = Utf8("hidden"), CardNumber = Utf8("4111111111111111"), SecurityCode = Utf8("987"), OldPasswords = [new() { Password = Utf8("hidden") }], Expiry = "04/29"
    };

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("café")]
    [InlineData("cafe")]
    [InlineData("CAFE\u0301")]
    [InlineData("zurich CAF")]
    [InlineData("ZÜR")]
    [InlineData("jane@")]
    [InlineData("org shop")]
    [InlineData("trinken\tdoe\u00A0first")]
    [InlineData("&")]
    public void Every_word_can_be_anywhere(string search) => Assert.True(EntrySearch.Matches(Cafe, search, Everything));

    [Theory]
    [InlineData("tea")]
    [InlineData("cafe tea")]
    [InlineData("caféé")]
    [InlineData("hidden")]
    [InlineData("4111")]
    [InlineData("1111")]
    [InlineData("987")]
    [InlineData("04/29")]
    public void Secrets_and_missing_words_match_nothing(string search) => Assert.False(EntrySearch.Matches(Cafe, search, Everything));

    [Theory]
    [InlineData("instagram")]
    [InlineData("INSTAGRAM")]
    public void Turkish_letters_do_not_hide_an_entry(string search)
    {
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        Assert.True(EntrySearch.Matches(Login("Instagram"), search, Everything));
    }

    [Fact]
    public void Filters_and_words_all_have_to_fit()
    {
        var entries = new[] { Login("One"), Login("Two").With(e => (e.Favourite, e.Folder) = (false, "work")), Card("Three"), Note("Four") };
        string Found(string search, EntryFilter filter) => string.Join(' ', entries.Where(entry => EntrySearch.Matches(entry, search, filter)).Select(entry => entry.Title));

        Assert.Equal("One Two Three Four", Found("", new()));
        Assert.Equal("One Two", Found("", new(EntryKind.Login)));
        Assert.Equal("Three", Found("", new(EntryKind.Card)));
        Assert.Equal("One Two", Found("", new(Folder: "WORK")));
        Assert.Equal("Three", Found("", new(Folder: "")));
        Assert.Equal("Four", Found("", new(EntryKind.Note, Folder: "Home")));
        Assert.Equal("Two", Found("tw", new(EntryKind.Login, Folder: "Work")));
        Assert.Equal("", Found("two", new(EntryKind.Note)));
    }

    [Fact]
    public void Folders_are_sorted_and_listed_once()
    {
        var entries = new[] { "Zoo", "", "work", "Ärzte", "Work", "apps", " ", "Bank", "WORK" }.Select(folder => Note().With(e => e.Folder = folder));
        Assert.Equal(["apps", "Ärzte", "Bank", "work", "Zoo"], EntrySearch.Folders(entries));
        Assert.Empty(EntrySearch.Folders([]));
    }

    [Fact]
    public void Favourites_come_first_and_then_the_title_decides()
    {
        static Entry Named(string title, string user = "", bool favourite = false) => new() { Title = title, User = user, Favourite = favourite };
        Entry[] entries = [Named("zebra"), Named("Ärzte"), Named("bank", "b"), Named("Bank", "A"), Named("apple"), Named("Zoo", favourite: true), Named("BANK", "c"), Named("music", favourite: true)];

        Assert.Equal(["music", "Zoo", "apple", "Ärzte", "Bank", "bank", "BANK", "zebra"], EntrySearch.Sorted(entries).Select(entry => entry.Title));
        Assert.Empty(EntrySearch.Sorted([]));
    }

    [Fact]
    public void Equal_entries_never_swap_places()
    {
        var entries = Enumerable.Range(0, 50).Select(_ => new Entry { Title = "Same", User = "same" }).ToList();
        var expected = EntrySearch.Sorted(entries).Select(entry => entry.Id).ToList();
        Assert.Equal(expected.Order(), expected);
        Assert.Equal(expected, EntrySearch.Sorted(entries.AsEnumerable().Reverse()).Select(entry => entry.Id));
    }

    // The list sorts and searches on every key press. The limit is far above what it takes, because a busy PC must not fail the test.
    [Fact]
    public void Thousands_of_entries_are_quick()
    {
        var random = new Random(1);
        var entries = Enumerable.Range(0, 5_000).Select(i => Login($"Service {random.Next(1_000)}").With(e => (e.User, e.Favourite) = ($"user{i}@example.com", i % 10 == 0))).ToList();
        var watch = Stopwatch.StartNew();
        Assert.Equal(5_000, EntrySearch.Sorted(entries).Count);
        Assert.Equal(5_000, entries.Count(entry => EntrySearch.Matches(entry, "service example", Everything)));
        Assert.InRange(watch.ElapsedMilliseconds, 0, 1_000);
    }
}
