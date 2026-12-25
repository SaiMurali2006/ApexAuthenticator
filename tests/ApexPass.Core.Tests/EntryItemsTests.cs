using System.Collections;
using System.Reflection;
using static ApexPass.Core.Tests.TestEntries;

namespace ApexPass.Core.Tests;

public sealed class EntryItemsTests
{
    private static readonly EntryItems Items = new();

    private static readonly PropertyInfo[] Fields = [.. typeof(Entry).GetProperties().Where(property => property.CanWrite)];

    [Fact]
    public void The_name_of_the_list_never_changes() => Assert.Equal("entries", Items.ListName);

    // The next three tests look at every field there is, so a new one can't be forgotten.
    [Fact]
    public void A_copy_has_every_field_and_shares_no_array_or_list()
    {
        var (entry, id) = (Full(), Guid.NewGuid());
        var empty = new Entry();
        var copy = Items.Copy(entry, id);

        Assert.Equal(id, copy.Id);
        copy.Id = entry.Id;
        Assert.Equal(Describe(entry), Describe(copy));
        Assert.All(Fields, field =>
        {
            Assert.NotEqual(field.GetValue(empty), field.GetValue(entry));
            Assert.Equal(field.GetValue(entry) is byte[] or string or ValueType ? field.GetValue(entry) : null, field.GetValue(copy) is byte[] or string or ValueType ? field.GetValue(copy) : null);
            if (field.PropertyType != typeof(string) && field.GetValue(entry) is IEnumerable shared) Assert.NotSame(shared, field.GetValue(copy));
        });
        Assert.All(entry.OldPasswords.Zip(copy.OldPasswords), pair => Assert.NotSame(pair.First, pair.Second));

        var before = Describe(entry);
        foreach (var secret in Items.SecretsOf(copy)) Array.Clear(secret);
        copy.Websites.Clear();
        copy.OldPasswords.Clear();
        Assert.Equal(before, Describe(entry));
    }

    [Fact]
    public void Assigning_hands_over_everything_but_the_id()
    {
        var (target, source) = (new Entry(), Full());
        var id = target.Id;
        Items.Assign(target, source);
        Assert.Equal(id, target.Id);
        Assert.All(Fields.Where(field => field.Name != nameof(Entry.Id)), field =>
        {
            if (field.PropertyType.IsValueType) Assert.Equal(field.GetValue(source), field.GetValue(target));
            else Assert.Same(field.GetValue(source), field.GetValue(target));
        });
    }

    [Fact]
    public void Every_array_is_a_secret_that_gets_wiped()
    {
        var entry = Full();
        var arrays = Fields.Select(field => field.GetValue(entry)).OfType<byte[]>().Concat(entry.OldPasswords.Select(old => old.Password)).ToHashSet();
        Assert.Equal(6, arrays.Count);
        Assert.True(arrays.SetEquals(Items.SecretsOf(entry)));
        Assert.Equal(["Password", "ReplacedUtc"], typeof(OldPassword).GetProperties().Select(property => property.Name).Order());
    }

    public static TheoryData<string> BrokenNames => [.. Broken.Keys];

    internal static readonly Dictionary<string, Action<Entry>> Broken = new()
    {
        ["no title"] = e => e.Title = "",
        ["blank title"] = e => e.Title = " \t",
        ["null title"] = e => e.Title = null!,
        ["null folder"] = e => e.Folder = null!,
        ["null user"] = e => e.User = null!,
        ["null holder"] = e => e.Holder = null!,
        ["null expiry"] = e => e.Expiry = null!,
        ["null notes"] = e => e.Notes = null!,
        ["null password"] = e => e.Password = null!,
        ["null number"] = e => e.CardNumber = null!,
        ["null code"] = e => e.SecurityCode = null!,
        ["null websites"] = e => e.Websites = null!,
        ["null website"] = e => e.Websites.Add(null!),
        ["null old passwords"] = e => e.OldPasswords = null!,
        ["null old password"] = e => e.OldPasswords.Add(null!),
        ["old password without bytes"] = e => e.OldPasswords[1].Password = null!,
        ["unknown kind"] = e => e.Kind = (EntryKind)3,
        ["negative kind"] = e => e.Kind = (EntryKind)(-1),
        ["long title"] = e => e.Title = new string('x', EntryItems.MaxText + 1),
        ["long folder"] = e => e.Folder = new string('x', EntryItems.MaxText + 1),
        ["long user"] = e => e.User = new string('x', EntryItems.MaxText + 1),
        ["long holder"] = e => e.Holder = new string('x', EntryItems.MaxText + 1),
        ["long website"] = e => e.Websites.Add(new string('x', EntryItems.MaxWebsite + 1)),
        ["many websites"] = e => e.Websites = [.. Enumerable.Repeat("example.com", EntryItems.MaxWebsites + 1)],
        ["long password"] = e => e.Password = Ascii(EntryItems.MaxPassword + 1),
        ["long notes"] = e => e.Notes = Ascii(EntryItems.MaxNotes + 1),
        ["long old password"] = e => e.OldPasswords[0].Password = Ascii(EntryItems.MaxPassword + 1),
        ["many old passwords"] = e => e.OldPasswords = [.. Enumerable.Range(0, EntryItems.MaxOldPasswords + 1).Select(_ => new OldPassword())],
        ["long number"] = e => e.CardNumber = Ascii(EntryItems.MaxCardDigits + 1),
        ["long code"] = e => e.SecurityCode = Ascii(EntryItems.MaxCodeDigits + 1),
        ["number with a space"] = e => e.CardNumber = Utf8("4111 1111"),
        ["code with a letter"] = e => e.SecurityCode = Utf8("12a"),
        ["number in other digits"] = e => e.CardNumber = Utf8("٤١١١"),
        ["month 13"] = e => e.Expiry = "13/29",
        ["month 0"] = e => e.Expiry = "00/29",
        ["short expiry"] = e => e.Expiry = "4/29",
        ["long expiry"] = e => e.Expiry = "04/2029",
        ["expiry in letters"] = e => e.Expiry = "April",
        ["password that isn't UTF-8"] = e => e.Password = [0xFF],
        ["notes that aren't UTF-8"] = e => e.Notes = [0x61, 0xC3],
        ["old password that isn't UTF-8"] = e => e.OldPasswords[1].Password = [0xED, 0xA0, 0x80]
    };

    [Theory]
    [MemberData(nameof(BrokenNames))]
    public void What_could_not_be_shown_again_is_refused(string name)
    {
        var error = Assert.Throws<ArgumentException>(() => Items.Validate(Full().With(Broken[name])));
        Assert.Equal("The entry has missing or unsupported values.", error.Message);
    }

    [Fact]
    public void Nothing_at_all_is_refused_too() => Assert.Throws<ArgumentException>(() => Items.Validate(null!));

    [Fact]
    public void Real_entries_are_fine_even_with_little_in_them()
    {
        Assert.All(
            [
                Login(), Card(), Note(), Full(), AtTheLimits(),
                new() { Title = "No password" }, new() { Kind = EntryKind.Card, Title = "No number" }, new() { Kind = EntryKind.Note, Title = "Empty" },
                Card().With(e => e.CardNumber = Utf8("12")), Card().With(e => e.Expiry = "12/00"), Card().With(e => e.Expiry = "10/99"),
                Login().With(e => e.Websites = ["", "not an address"])
            ],
            Items.Validate);
    }

    internal static Entry AtTheLimits() => new()
    {
        Title = new string('x', EntryItems.MaxText),
        Folder = new string('x', EntryItems.MaxText),
        User = new string('x', EntryItems.MaxText),
        Holder = new string('x', EntryItems.MaxText),
        Websites = [.. Enumerable.Repeat(new string('x', EntryItems.MaxWebsite), EntryItems.MaxWebsites)],
        Password = Ascii(EntryItems.MaxPassword),
        Notes = Ascii(EntryItems.MaxNotes),
        OldPasswords = [.. Enumerable.Range(0, EntryItems.MaxOldPasswords).Select(_ => new OldPassword { Password = Ascii(EntryItems.MaxPassword), ReplacedUtc = Time })],
        CardNumber = Ascii(EntryItems.MaxCardDigits),
        SecurityCode = Ascii(EntryItems.MaxCodeDigits)
    };

    private static byte[] Ascii(int length) => [.. Enumerable.Repeat((byte)'1', length)];

    [Fact]
    public void The_same_entry_is_the_same_whatever_its_id_folder_and_dates()
    {
        var other = Full().With(e => (e.Folder, e.Favourite, e.CreatedUtc, e.ChangedUtc, e.PasswordChangedUtc) = ("Other", false, default, default, default));
        other.OldPasswords[0].ReplacedUtc = default;
        Assert.True(Items.AreSame(Full(), other));
        Assert.Equal(Items.HashOf(Full()), Items.HashOf(other));
    }

    public static TheoryData<string> DifferenceNames => [.. Differences.Keys];

    private static readonly Dictionary<string, Action<Entry>> Differences = new()
    {
        ["kind"] = e => e.Kind = EntryKind.Note,
        ["title"] = e => e.Title = "example",
        ["user"] = e => e.User = "",
        ["website"] = e => e.Websites[1] = "example.net",
        ["fewer websites"] = e => e.Websites.RemoveAt(1),
        ["password"] = e => e.Password[^1]++,
        ["shorter password"] = e => e.Password = e.Password[..^1],
        ["notes"] = e => e.Notes = [],
        ["old password"] = e => e.OldPasswords[1].Password[0]++,
        ["fewer old passwords"] = e => e.OldPasswords.RemoveAt(1),
        ["number"] = e => e.CardNumber[0]++,
        ["code"] = e => e.SecurityCode[0]++,
        ["holder"] = e => e.Holder = "Someone Else",
        ["expiry"] = e => e.Expiry = "04/30"
    };

    [Theory]
    [MemberData(nameof(DifferenceNames))]
    public void Any_other_difference_makes_it_another_entry(string name)
    {
        var changed = Full().With(Differences[name]);
        Assert.False(Items.AreSame(Full(), changed));
        Assert.False(Items.AreSame(changed, Full()));
        Assert.NotEqual(Items.HashOf(Full()), Items.HashOf(changed));
    }
}
