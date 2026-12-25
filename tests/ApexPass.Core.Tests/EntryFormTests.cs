using System.Globalization;
using System.Text;
using static ApexPass.Core.Tests.TestEntries;

namespace ApexPass.Core.Tests;

public sealed class EntryFormTests
{
    private static readonly DateTime Now = Time.AddDays(30);

    private static readonly EntryDraft NewLogin = new() { Title = "Example" };
    private static readonly EntryDraft NewCard = new() { Kind = EntryKind.Card, Title = "Card" };

    private static EntryForm Read(EntryDraft draft, Entry? existing = null) => EntryForm.Read(draft, existing, Now);

    // Also proves that the vault would take it.
    private static Entry Accept(EntryDraft draft, Entry? existing = null)
    {
        var form = Read(draft, existing);
        Assert.True(form is { TitleError: null, WebsiteError: null, CardError: null, SecurityCodeError: null, ExpiryError: null });
        new EntryItems().Validate(form.Entry!);
        return form.Entry!;
    }

    [Fact]
    public void Texts_are_trimmed_but_never_the_password_or_the_notes()
    {
        var login = Accept(new()
        {
            Title = " Example ", Folder = " Work ", Favourite = true, Notes = " two\r\nlines ", User = " me ", Password = "  sp ace\t", Websites = " example.com \r\n\r\n http://example.org "
        });
        Assert.Equal(("Example", "Work", true, "me"), (login.Title, login.Folder, login.Favourite, login.User));
        Assert.Equal((" two\r\nlines ", "  sp ace\t"), (Encoding.UTF8.GetString(login.Notes), Encoding.UTF8.GetString(login.Password)));
        Assert.Equal(["example.com", "http://example.org"], login.Websites);
        Assert.Equal((Now, Now, Now), (login.CreatedUtc, login.ChangedUtc, login.PasswordChangedUtc));
        Assert.NotEqual(Guid.Empty, login.Id);
        Assert.Empty(login.OldPasswords);

        Assert.Equal("Test Person", Accept(NewCard with { Holder = " Test Person " }).Holder);
    }

    [Fact]
    public void A_title_is_required_but_a_website_can_give_one()
    {
        Assert.Equal("Give it a title.", Read(new()).TitleError);
        Assert.Equal("Give it a title.", Read(new() { Title = " \t", Password = "fake" }).TitleError);
        Assert.Equal("Give it a title.", Read(new() { Kind = EntryKind.Note, Websites = "example.com" }).TitleError);
        Assert.Equal("Give it a title.", Read(new() { Websites = "file:///C:/router.html" }).TitleError);

        Assert.Equal("www.example.com", Accept(new() { Websites = "https://user:fake@WWW.example.com/login\nexample.org" }).Title);
        Assert.Equal("example.org", Accept(new() { Websites = "file:///C:/router.html\nexample.org" }).Title);
        Assert.Equal("Mine", Accept(new() { Title = "Mine", Websites = "example.com" }).Title);
    }

    [Fact]
    public void Only_a_title_is_needed()
    {
        Assert.Empty(Accept(NewLogin).Password);
        Assert.Empty(Accept(NewCard).CardNumber);
        Assert.Empty(Accept(new() { Kind = EntryKind.Note, Title = "Note" }).Notes);
    }

    // Text boxes use \r for a new line on one system and \n on another.
    [Theory]
    [InlineData("example.com\rexample.org")]
    [InlineData("example.com\nexample.org\n")]
    [InlineData("example.com\r\nexample.org\r\nexample.com\r\nEXAMPLE.org")]
    public void Each_website_is_kept_once(string websites) => Assert.Equal(["example.com", "example.org"], Accept(NewLogin with { Websites = websites }).Websites);

    [Fact]
    public void Websites_stay_as_they_were_typed()
    {
        const string Typed = "Example.com/Path\nhttp://example.com\nhttps://example.com/?q=1#part\nandroidapp://com.example.app\nlocalhost:8080";
        Assert.Equal(Typed.Split('\n'), Accept(NewLogin with { Websites = Typed }).Websites);
    }

    [Theory]
    [InlineData("my website")]
    [InlineData("example.com\nhttps://")]
    public void A_website_that_cannot_be_an_address_is_refused(string websites)
    {
        var form = Read(NewLogin with { Websites = websites });
        Assert.StartsWith("Check the websites.", form.WebsiteError);
        Assert.Null(form.Entry);
    }

    [Theory]
    [InlineData("4111 1111 1111 1111", "4111111111111111")]
    [InlineData("4111-1111-1111-1111", "4111111111111111")]
    [InlineData(" 4111\u00A01111–1111 1111 ", "4111111111111111")]
    [InlineData("378282246310005", "378282246310005")]
    [InlineData("400000000002", "400000000002")]
    [InlineData("4000000000000000006", "4000000000000000006")]
    [InlineData("", "")]
    [InlineData("  ", "")]
    public void Card_numbers_can_have_spaces_and_dashes(string typed, string stored) =>
        Assert.Equal(stored, Encoding.UTF8.GetString(Accept(NewCard with { CardNumber = typed }).CardNumber));

    [Theory]
    [InlineData("4111", "Check the card number. It has 12 to 19 digits.")]
    [InlineData("42222222222", "Check the card number. It has 12 to 19 digits.")]
    [InlineData("40000000000000000000", "Check the card number. It has 12 to 19 digits.")]
    [InlineData("4111x111111111111", "Check the card number. It has 12 to 19 digits.")]
    [InlineData("٤١١١١١١١١١١١١١١١", "Check the card number. It has 12 to 19 digits.")]
    [InlineData("4111111111111112", "Check the card number. One of the digits isn't right.")]
    [InlineData("1411111111111111", "Check the card number. One of the digits isn't right.")]
    public void A_mistyped_card_number_is_noticed(string typed, string message)
    {
        var form = Read(NewCard with { CardNumber = typed });
        Assert.Equal(message, form.CardError);
        Assert.Null(form.Entry);
    }

    [Theory]
    [InlineData("123", true)]
    [InlineData(" 1234 ", true)]
    [InlineData("", true)]
    [InlineData("12", false)]
    [InlineData("12345", false)]
    [InlineData("12a", false)]
    public void A_security_code_has_three_or_four_digits(string typed, bool valid)
    {
        var form = Read(NewCard with { SecurityCode = typed });
        Assert.Equal(valid ? null : "Check the security code. It has 3 or 4 digits.", form.SecurityCodeError);
        Assert.Equal(valid ? typed.Trim() : null, form.Entry is null ? null : Encoding.UTF8.GetString(form.Entry.SecurityCode));
    }

    [Theory]
    [InlineData("1/27", "01/27")]
    [InlineData("01/27", "01/27")]
    [InlineData("01/2027", "01/27")]
    [InlineData(" 12 / 30 ", "12/30")]
    [InlineData("10/2005", "10/05")]
    [InlineData("", "")]
    [InlineData(" ", "")]
    public void Expiry_dates_are_stored_in_one_form(string typed, string stored) => Assert.Equal(stored, Accept(NewCard with { Expiry = typed }).Expiry);

    [Theory]
    [InlineData("13/27")]
    [InlineData("0/27")]
    [InlineData("001/27")]
    [InlineData("1/7")]
    [InlineData("1/027")]
    [InlineData("1/1999")]
    [InlineData("1/2100")]
    [InlineData("0127")]
    [InlineData("1/2/27")]
    [InlineData("-1/27")]
    [InlineData("Jan/27")]
    [InlineData("/")]
    public void Other_expiry_dates_are_refused(string typed)
    {
        var form = Read(NewCard with { Expiry = typed });
        Assert.StartsWith("Check the expiry date.", form.ExpiryError);
        Assert.Null(form.Entry);
    }

    [Fact]
    public void Numbers_are_read_the_same_in_every_culture()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
            Assert.Equal("01/27", Accept(NewCard with { Expiry = "1/27", CardNumber = "4111111111111111" }).Expiry);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Every_mistake_is_shown_at_once()
    {
        Assert.True(Read(new() { Kind = EntryKind.Card, CardNumber = "1", Expiry = "x" }) is { TitleError: not null, CardError: not null, ExpiryError: not null, Entry: null });
        Assert.True(Read(new() { Websites = "a b" }) is { TitleError: not null, WebsiteError: not null, Entry: null });
    }

    [Fact]
    public void Only_the_fields_of_its_kind_are_checked_and_kept()
    {
        var everything = new EntryDraft
        {
            Title = "Mixed", Folder = "Work", Notes = "note", User = "me", Password = "fake", Websites = "example.com", Holder = "Test Person", CardNumber = "4111111111111111", Expiry = "1/27", SecurityCode = "123"
        };
        var broken = everything with { Websites = "a b", CardNumber = "1", Expiry = "x", SecurityCode = "x" };

        var note = Accept(broken with { Kind = EntryKind.Note });
        Assert.True(note is { Folder: "Work", Notes.Length: 4, User: "", Password: [], Websites: [], Holder: "", CardNumber: [], Expiry: "", SecurityCode: [] });
        var card = Accept(everything with { Kind = EntryKind.Card, Websites = "a b" });
        Assert.True(card is { Notes.Length: 4, User: "", Password: [], Websites: [], Holder: "Test Person", CardNumber.Length: 16, Expiry: "01/27", SecurityCode.Length: 3 });
        var login = Accept(broken with { Websites = "example.com" });
        Assert.True(login is { Notes.Length: 4, User: "me", Password.Length: 4, Websites: ["example.com"], Holder: "", CardNumber: [], Expiry: "", SecurityCode: [] });
    }

    [Fact]
    public void Leftovers_of_another_kind_are_dropped_on_the_next_edit()
    {
        var mixed = Full();
        var card = Accept(EntryForm.Edit(mixed), mixed);
        Assert.True(card is { User: "", Password: [], Websites: [], OldPasswords: [], CardNumber.Length: 16 });
        mixed.Kind = EntryKind.Login;
        var login = Accept(EntryForm.Edit(mixed), mixed);
        Assert.True(login is { Holder: "", CardNumber: [], SecurityCode: [], Expiry: "", OldPasswords.Count: 2 });
    }

    // Limits

    [Fact]
    public void Too_much_text_has_a_message_and_the_most_allowed_can_be_saved()
    {
        static string X(int length) => new('x', length);
        var longest = new EntryDraft
        {
            Title = X(EntryItems.MaxText), Folder = X(EntryItems.MaxText), User = X(EntryItems.MaxText), Password = X(EntryItems.MaxPassword), Notes = X(EntryItems.MaxNotes),
            Websites = string.Join('\n', Enumerable.Range(100, EntryItems.MaxWebsites).Select(i => $"example.com/{i}{X(EntryItems.MaxWebsite - 15)}"))
        };
        Assert.Equal(EntryItems.MaxWebsite, Accept(longest).Websites[0].Length);
        Accept(NewCard with { Holder = X(EntryItems.MaxText) });

        Assert.Equal("That title is too long. Shorten it.", Read(longest with { Title = X(EntryItems.MaxText + 1) }).TitleError);
        Assert.StartsWith("The folder name is too long.", Read(longest with { Folder = X(EntryItems.MaxText + 1) }).TitleError);
        Assert.StartsWith("The user name is too long.", Read(longest with { User = X(EntryItems.MaxText + 1) }).TitleError);
        Assert.StartsWith("The password is too long.", Read(longest with { Password = X(EntryItems.MaxPassword - 1) + "é" }).TitleError);
        Assert.StartsWith("The notes are too long.", Read(longest with { Notes = X(EntryItems.MaxNotes - 1) + "é" }).TitleError);
        Assert.StartsWith("That's too many websites.", Read(longest with { Websites = longest.Websites + "\nexample.org" }).WebsiteError);
        Assert.StartsWith("One of the websites is too long.", Read(NewLogin with { Websites = "example.com/" + X(EntryItems.MaxWebsite) }).WebsiteError);
        Assert.StartsWith("The name on the card is too long.", Read(NewCard with { Holder = X(EntryItems.MaxText + 1) }).CardError);
    }

    // Editing

    [Fact]
    public void Opening_and_saving_without_a_change_keeps_everything()
    {
        Assert.All([Login(), Card(), Note()], entry =>
        {
            var before = Describe(entry);
            var saved = Accept(EntryForm.Edit(entry), entry);
            Assert.Equal(Now, saved.ChangedUtc);
            saved.ChangedUtc = entry.ChangedUtc;
            Assert.Equal(before, Describe(saved));
            Assert.Equal(before, Describe(entry));
        });
    }

    [Fact]
    public void The_result_shares_nothing_with_the_entry_being_edited()
    {
        var entry = Login();
        var before = Describe(entry);
        var form = Read(EntryForm.Edit(entry) with { Password = "changed-fake" }, entry);
        form.Entry!.Websites.Clear();
        form.Clear();
        Assert.All(new EntryItems().SecretsOf(form.Entry), secret => Assert.All(secret, value => Assert.Equal(0, value)));
        Assert.Equal(before, Describe(entry));
        Read(new()).Clear();
    }

    [Fact]
    public void A_replaced_password_goes_to_the_front_of_the_old_ones()
    {
        var entry = Login();
        var saved = Accept(EntryForm.Edit(entry) with { Password = "changed-fake" }, entry);
        Assert.Equal("changed-fake"u8, saved.Password);
        Assert.Equal(["not-a-real-password", "older-fake", "oldest-fake"], saved.OldPasswords.Select(old => Encoding.UTF8.GetString(old.Password)));
        Assert.Equal([Now, Time.AddDays(-1), Time.AddDays(-2)], saved.OldPasswords.Select(old => old.ReplacedUtc));
        Assert.Equal((entry.Id, entry.CreatedUtc, Now, Now), (saved.Id, saved.CreatedUtc, saved.ChangedUtc, saved.PasswordChangedUtc));

        var emptied = Accept(EntryForm.Edit(saved) with { Password = "" }, saved);
        Assert.Equal("changed-fake"u8, emptied.OldPasswords[0].Password);
        // There is no old password when there was none.
        var filled = Accept(EntryForm.Edit(emptied) with { Password = "new-fake" }, emptied);
        Assert.Equal(4, filled.OldPasswords.Count);
        Assert.Equal(Now, filled.PasswordChangedUtc);
    }

    [Fact]
    public void Only_the_last_five_old_passwords_stay()
    {
        var entry = Login(password: "fake-0");
        for (var i = 1; i <= 8; i++) entry = Accept(EntryForm.Edit(entry) with { Password = $"fake-{i}" }, entry);
        Assert.Equal(["fake-7", "fake-6", "fake-5", "fake-4", "fake-3"], entry.OldPasswords.Select(old => Encoding.UTF8.GetString(old.Password)));
    }

    // Bitwarden allows patterns as websites and any number as a card number.
    [Fact]
    public void What_an_import_brought_in_does_not_stop_other_edits()
    {
        var login = Login().With(e => e.Websites = ["^https://.*", "example.com"]);
        Assert.Equal(["^https://.*", "example.net"], Accept(EntryForm.Edit(login) with { Websites = "^https://.*\nexample.net" }, login).Websites);
        Assert.NotNull(Read(EntryForm.Edit(login) with { Websites = "^http://.*" }, login).WebsiteError);

        var card = Card().With(e => e.CardNumber = Utf8("12345678"));
        Assert.Equal("Renamed", Accept(EntryForm.Edit(card) with { Title = "Renamed", CardNumber = "1234 5678" }, card).Title);
        Assert.NotNull(Read(EntryForm.Edit(card) with { CardNumber = "12345679" }, card).CardError);

        var code = Card().With(e => e.SecurityCode = Utf8("12"));
        Assert.Equal("Renamed", Accept(EntryForm.Edit(code) with { Title = "Renamed" }, code).Title);
        Assert.NotNull(Read(EntryForm.Edit(code) with { SecurityCode = "13" }, code).SecurityCodeError);

        var history = Login().With(e => e.OldPasswords = [.. Enumerable.Range(0, 8).Select(i => new OldPassword { Password = Utf8($"fake-{i}"), ReplacedUtc = Time })]);
        Assert.Equal(8, Accept(EntryForm.Edit(history) with { Title = "Renamed" }, history).OldPasswords.Count);
    }

    [Fact]
    public void Addresses_that_differ_only_in_upper_and_lower_case_all_stay()
    {
        var login = Login().With(e => e.Websites = ["https://short.example/AbC", "https://short.example/aBc"]);
        Assert.Equal(login.Websites, Accept(EntryForm.Edit(login), login).Websites);
        Assert.Equal(["example.com"], Accept(EntryForm.Edit(login) with { Websites = "example.com\nexample.com" }, login).Websites);
    }

    [Fact]
    public void The_editor_shows_what_is_stored()
    {
        var login = EntryForm.Edit(Login());
        Assert.Equal((EntryKind.Login, "Example", "Work", true), (login.Kind, login.Title, login.Folder, login.Favourite));
        Assert.Equal(("Line 1\nLine 2", "test@example.com", "not-a-real-password"), (login.Notes, login.User, login.Password));
        Assert.Equal("https://example.com/login\nexample.org", login.Websites);
        var card = EntryForm.Edit(Card());
        Assert.Equal((EntryKind.Card, "Test Person", "4111111111111111", "04/29", "123"), (card.Kind, card.Holder, card.CardNumber, card.Expiry, card.SecurityCode));
    }
}
