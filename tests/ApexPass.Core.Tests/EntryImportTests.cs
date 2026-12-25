using System.Globalization;
using System.Text;
using Apex.App;
using Apex.Vault;
using static ApexPass.Core.Tests.TestEntries;

namespace ApexPass.Core.Tests;

public sealed class EntryImportTests
{
    private const string ChromeHeader = "name,url,username,password,note\n";
    private const string BitwardenHeader = "folder,favorite,type,name,notes,fields,reprompt,login_uri,login_username,login_password,login_totp\n";

    private const string Unknown = "ApexPass can't read this file. Choose a password export from Chrome, Edge, Brave, Opera, Firefox or Bitwarden.";
    private const string Damaged = "This file is damaged or incomplete. Export your passwords again and choose the new file.";

    private static readonly DateTime Now = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);

    private static readonly string[] FixtureNames =
    [
        "import-chrome.csv", "import-chrome-old.csv", "import-firefox.csv", "import-bitwarden.csv", "import-bitwarden-organisation.csv",
        "import-bitwarden.json", "import-bitwarden-organisation.json"
    ];

    public static TheoryData<string> Fixtures => [.. FixtureNames];

    // Git may have changed the line breaks.
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name)).ReplaceLineEndings("\n");

    private static ImportedFile Read(string text) => Read(Utf8(text));

    // Every file in these tests goes through here. The vault refuses a whole import when a single entry breaks a rule.
    private static ImportedFile Read(byte[] file)
    {
        var before = file.ToArray();
        var imported = EntryImport.Read(file, Now);
        Assert.Equal(before, file);
        foreach (var entry in imported.Entries) new EntryItems().Validate(entry);
        Assert.Equal(imported.Entries.Count, imported.Entries.Select(entry => entry.Id).Distinct().Count());
        Assert.InRange(imported.CodesLeftOut, 0, imported.Entries.Count);
        return imported;
    }

    private static Entry Single(string text)
    {
        var imported = Read(text);
        Assert.Equal(0, imported.Unreadable);
        return Assert.Single(imported.Entries);
    }

    private static string Problem(byte[] file)
    {
        var exception = Assert.Throws<IOException>(() => EntryImport.Read(file, Now));
        // The screens only repeat messages that come from our own code.
        Assert.Equal(exception.Message, UserText.Describe(exception));
        Assert.Null(exception.InnerException);
        return exception.Message;
    }

    private static string Problem(string text) => Problem(Utf8(text));

    private static string Text(byte[] secret) => Encoding.UTF8.GetString(secret);

    private static string DescribeAll(ImportedFile file) => $"{file.Source} {file.Unreadable} {file.CodesLeftOut}\n" + Describe(file.Entries.Select(entry => entry.With(e => e.Id = Guid.Empty)));

    private static string Item(string properties) => $$"""{"encrypted":false,"folders":[{"id":"f1","name":"Work"}],"items":[{{{properties}}}]}""";

    // Formats

    [Fact]
    public void Chrome_and_its_relatives()
    {
        var file = Read(Fixture("import-chrome.csv"));
        Assert.Equal(("Chrome, Edge, Brave or Opera", 0, 0), (file.Source, file.Unreadable, file.CodesLeftOut));
        Assert.Equal(["example.com", "Example App", "shop.example", "192.168.0.1"], file.Entries.Select(entry => entry.Title));
        Assert.Equal(["fake,pass\"word 1", "fäke-ünï-日本", "fake-3", "fake-4"], file.Entries.Select(entry => Text(entry.Password)));
        Assert.Equal(["ada@example.com", "ada", "ada", "admin"], file.Entries.Select(entry => entry.User));
        Assert.Equal("First line\nSecond line, with a comma", Text(file.Entries[2].Notes));
        Assert.Equal(["android://ZmFrZS1oYXNo==@com.example.app/"], file.Entries[1].Websites);
        // The file has no dates, so nobody knows how old the passwords are.
        Assert.All(file.Entries, entry => Assert.Equal((EntryKind.Login, Now, Now, default), (entry.Kind, entry.CreatedUtc, entry.ChangedUtc, entry.PasswordChangedUtc)));

        Assert.Equal("fake-1", Text(Single(Fixture("import-chrome-old.csv")).Password));
    }

    [Fact]
    public void Firefox()
    {
        // The third row holds the keys of Firefox's own account. Its password list doesn't show that one either.
        var file = Read(Fixture("import-firefox.csv"));
        Assert.Equal(("Firefox", 2, 0, 0), (file.Source, file.Entries.Count, file.Unreadable, file.CodesLeftOut));
        var (first, second) = (file.Entries[0], file.Entries[1]);
        Assert.Equal(("example.com", "ada@example.com", "fake \"quoted\" 1"), (first.Title, first.User, Text(first.Password)));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1_600_000_000).UtcDateTime, first.CreatedUtc);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1_650_000_000).UtcDateTime, first.PasswordChangedUtc);
        Assert.Equal(DateTimeKind.Utc, first.PasswordChangedUtc.Kind);
        Assert.Equal(("router.example", "", "https://router.example:8443"), (second.Title, second.User, second.Websites.Single()));
    }

    [Fact]
    public void Bitwarden_as_a_table()
    {
        var file = Read(Fixture("import-bitwarden.csv"));
        Assert.Equal(("Bitwarden", 3, 0, 1), (file.Source, file.Entries.Count, file.Unreadable, file.CodesLeftOut));
        var (login, note, other) = (file.Entries[0], file.Entries[1], file.Entries[2]);
        Assert.Equal((EntryKind.Login, "Example", "Work", true, "ada", "fake,1"), (login.Kind, login.Title, login.Folder, login.Favourite, login.User, Text(login.Password)));
        Assert.Equal("A note\n\nPIN: 0000\nColour: blue\n2-step code not imported", Text(login.Notes));
        Assert.Equal(["https://example.com/login", "https://maps.example/@48.2,16.3,15z", "shop.example"], login.Websites);
        Assert.Equal((EntryKind.Note, "Door", "", false, "Line 1\nLine 2"), (note.Kind, note.Title, note.Folder, note.Favourite, Text(note.Notes)));
        Assert.Equal("other.example", other.Title);

        file = Read(Fixture("import-bitwarden-organisation.csv"));
        Assert.Equal([("Shared", "Sales,Support"), ("Rules", "")], file.Entries.Select(entry => (entry.Title, entry.Folder)));
    }

    [Fact]
    public void Bitwarden_logins()
    {
        var file = Read(Fixture("import-bitwarden.json"));
        Assert.Equal(("Bitwarden", 7, 0, 1), (file.Source, file.Entries.Count, file.Unreadable, file.CodesLeftOut));
        var login = file.Entries[0];
        Assert.Equal((EntryKind.Login, "Example", "Work", true, "ada@example.com", "fake \"1\" 🎉"), (login.Kind, login.Title, login.Folder, login.Favourite, login.User, Text(login.Password)));
        Assert.Equal(["https://example.com/login", "androidapp://com.example.app"], login.Websites);
        Assert.Equal("First line\nSecond line\n\nCustomer: 4711\nPIN: 0000\nNewsletter: false\nEmpty:\n2-step code not imported\nPasskey not imported: example.com", Text(login.Notes));
        // Newest first, though the file has them the other way round.
        Assert.Equal([("old-fake é", 2024), ("older-fake", 2022)], login.OldPasswords.Select(old => (Text(old.Password), old.ReplacedUtc.Year)));
        Assert.Equal(new DateTime(2024, 5, 1, 10, 0, 0, DateTimeKind.Utc), login.PasswordChangedUtc);
        Assert.Equal((2020, 2025, DateTimeKind.Utc), (login.CreatedUtc.Year, login.ChangedUtc.Year, login.CreatedUtc.Kind));
        Assert.DoesNotContain("JBSWY3DPEHPK3PXP", Describe(file.Entries));
    }

    [Fact]
    public void Bitwarden_notes_and_cards()
    {
        var entries = Read(Fixture("import-bitwarden.json")).Entries;
        Assert.Equal((EntryKind.Note, "Door", "Home/Büro", "Code 0000", 2023), (entries[1].Kind, entries[1].Title, entries[1].Folder, Text(entries[1].Notes), entries[1].PasswordChangedUtc.Year));

        var card = entries[2];
        Assert.Equal((EntryKind.Card, "Bank card", "Ada Example", "4111111111111111", "123", "04/29", "Brand: Visa"),
            (card.Kind, card.Title, card.Holder, Text(card.CardNumber), Text(card.SecurityCode), card.Expiry, Text(card.Notes)));
        // What doesn't fit the fields of a card isn't lost.
        Assert.Equal(("", "", ""), (Text(entries[3].CardNumber), Text(entries[3].SecurityCode), entries[3].Expiry));
        Assert.Equal("Ask at the desk\n\nExpires: 13/2029\nCard number: CLUB-42\nSecurity code: 12345", Text(entries[3].Notes));
    }

    [Fact]
    public void Bitwarden_identities_keys_and_bank_accounts_become_notes()
    {
        var entries = Read(Fixture("import-bitwarden.json")).Entries;
        Assert.All(entries.Skip(4), entry => Assert.Equal(EntryKind.Note, entry.Kind));
        Assert.Equal(
            """
            Shoe size: 38
            Title: Ms
            First name: Ada
            Last name: Example
            Address 1: 1 Example Street
            City: Vienna
            Postal code: 1010
            Country: AT
            Email: ada@example.com
            SSN: 000-00-0000
            Username: ada
            Passport number: X0000000
            """.ReplaceLineEndings("\n"), Text(entries[4].Notes));
        Assert.Equal("Private key: -----BEGIN FAKE KEY-----\nAAAA\n-----END FAKE KEY-----\nPublic key: ssh-ed25519 FAKE\nKey fingerprint: SHA256:fake", Text(entries[5].Notes));
        Assert.Equal("Bank name: Example Bank\nName on account: Ada Example\nAccount number: 000123\nPIN: 0000\nIBAN: AT000000000000000000", Text(entries[6].Notes));
    }

    [Fact]
    public void Bitwarden_organisations_have_collections_instead_of_folders()
    {
        var file = Read(Fixture("import-bitwarden-organisation.json"));
        Assert.Equal([("Shared", "Sales, Support"), ("House rules", "Support")], file.Entries.Select(entry => (entry.Title, entry.Folder)));
        Assert.Equal((0, 0), (file.Unreadable, file.CodesLeftOut));
    }

    [Theory]
    [InlineData("import-bitwarden-encrypted.json")]
    [InlineData("import-bitwarden-password-protected.json")]
    public void An_encrypted_export_says_how_to_make_another_one(string name) =>
        Assert.Equal("This Bitwarden export is encrypted, so ApexPass can't read it. Export again in Bitwarden as JSON or CSV without encryption, and choose that file.", Problem(Fixture(name)));

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Encoding_and_line_breaks_do_not_matter(string name)
    {
        var text = Fixture(name);
        var expected = DescribeAll(Read(text));
        foreach (var encoding in new Encoding[] { new UTF8Encoding(true), new UnicodeEncoding(false, true), new UnicodeEncoding(true, true) })
            Assert.Equal(expected, DescribeAll(Read([.. encoding.GetPreamble(), .. encoding.GetBytes(text)])));

        // Only the line breaks inside a field stay as they are.
        Assert.Equal(expected, DescribeAll(Read(text.ReplaceLineEndings("\r\n"))).Replace("\r", ""));
        Assert.Equal(expected, DescribeAll(Read("\r\n \n" + text + "\r\n\r\n")));
        if (name.EndsWith(".csv", StringComparison.Ordinal)) Assert.Equal(expected, DescribeAll(Read(text.TrimEnd().ReplaceLineEndings("\r"))).Replace("\r", "\\n"));
    }

    // Other files

    [Theory]
    [InlineData("hello")]
    [InlineData("name,url,username\nexample,https://example.com,ada")]
    [InlineData("name,url,username,password,password\na,b,c,d,e")]
    [InlineData("name;url;username;password\na;b;c;d")]
    // Another password manager, whose other columns would get lost.
    [InlineData("url,username,password,totp,extra,name,grouping,fav\nhttps://example.com,ada,fake-1,,,Example,,0")]
    [InlineData("\"name\",\"url")]
    [InlineData("name,url,username,\"password\"x\na,b,c,d")]
    [InlineData("{}")]
    [InlineData("{")]
    [InlineData("{ this is no JSON")]
    [InlineData("[]")]
    [InlineData("""{"items":[]}""")]
    [InlineData("""{"encrypted":false}""")]
    [InlineData("""{"encrypted":false,"items":{}}""")]
    [InlineData("""{"entries":[{"password":"fake-1"}],"version":2}""")]
    public void Anything_else_is_refused(string text) => Assert.Equal(Unknown, Problem(text));

    [Theory]
    [InlineData("")]
    [InlineData(" \r\n\t")]
    [InlineData("\uFEFF")]
    public void An_empty_file_says_so(string text) => Assert.Equal("This file is empty. Export your passwords again and choose the new file.", Problem(text));

    [Theory]
    [InlineData(ChromeHeader + "a,b,c,d,\"never closed\nx,y,z,w,\n")]
    // The quotes are off by one, so several rows ended up in one field.
    [InlineData(ChromeHeader + "a,\"b,c,d,\nx,\"y\",z,w,\n")]
    [InlineData("""{"encrypted":false,"items":[{"type":1}""")]
    [InlineData("""{"encrypted":false,"items":[]} more""")]
    [InlineData("""{"encrypted":false,"items":[{"type":1,}]}""")]
    [InlineData("""{"encrypted":false,"folders":[5],"items":[]}""")]
    public void A_damaged_file_is_refused_as_a_whole(string text) => Assert.Equal(Damaged, Problem(text));

    [Fact]
    public void Half_a_character_at_the_end_means_the_file_was_cut_off() => Assert.Equal(Damaged, Problem([0xFF, 0xFE, .. Encoding.Unicode.GetBytes(ChromeHeader), 0x61]));

    [Fact]
    public void A_message_never_repeats_the_file()
    {
        const string Secret = "zq-secret";
        foreach (var text in new[]
        {
            Secret, "{" + Secret, $$"""{"encrypted":false,"{{Secret}}":{{Secret}}}""", $$"""{"encrypted":false,"items":[{"password":"{{Secret}}" {{Secret}}}]}""",
            $"{ChromeHeader}a,b,c,\"{Secret}", $"{Secret},\"{Secret}\"{Secret}"
        })
            Assert.DoesNotContain(Secret, Problem(text));
    }

    // Tables

    [Theory]
    [InlineData("a,https://b.example,c,fake", "fake")]
    [InlineData("a,https://b.example,c,fake,\r\n", "fake")]
    [InlineData("a,https://b.example,c,\"fake\"", "fake")]
    [InlineData("a,https://b.example,c,\"a,b\"", "a,b")]
    [InlineData("a,https://b.example,c,\"\"\"\"", "\"")]
    [InlineData("a,https://b.example,c,\"\"\"a\"\"b\"\"\"\"\"", "\"a\"b\"\"")]
    [InlineData("a,https://b.example,c,\"1\r\n2\n3\"", "1\r\n2\n3")]
    [InlineData("a,https://b.example,c,a\"b", "a\"b")]
    // Spaces can be a part of a password.
    [InlineData("a,https://b.example,c, fake ,", " fake ")]
    [InlineData("a,https://b.example,c, fake ", " fake ")]
    [InlineData("a,https://b.example,c, \"fake\"", " \"fake\"")]
    [InlineData("a,https://b.example,c,\"\"", "")]
    [InlineData("a,https://b.example,c,", "")]
    [InlineData("a,https://b.example,c,\t'\\u0041", "\t'\\u0041")]
    public void A_password_is_read_exactly(string row, string password) => Assert.Equal(password, Text(Single(ChromeHeader + row).Password));

    [Fact]
    public void Column_names_may_come_in_any_order_and_case() =>
        Assert.Equal(("Example", "fake-1"), Single("\"Password\", URL ,Name,userName\nfake-1,https://example.com,Example,ada") is var entry ? (entry.Title, Text(entry.Password)) : default);

    [Theory]
    // No password column, so the row was cut off.
    [InlineData("a,https://b.example,c")]
    [InlineData("a")]
    // A comma without quotes moved everything.
    [InlineData("a,https://b.example,c,fake,note,more")]
    [InlineData("a,https://b.example,c,fake,,")]
    // Text behind a closing quote.
    [InlineData("a,https://b.example,c,\"fake\"1,")]
    [InlineData("a,https://b.example,c,fake\0,")]
    [InlineData("a\0,https://b.example,c,fake,")]
    // A browser never writes these.
    [InlineData("a,,,,")]
    [InlineData(",,,,note")]
    public void A_row_that_makes_no_sense_is_counted_and_the_others_are_read(string row)
    {
        var file = Read($"{ChromeHeader}{row}\nExample,https://example.com,ada,fake-1,\n{row}");
        Assert.Equal((1, 2), (file.Entries.Count, file.Unreadable));
        Assert.Equal("fake-1", Text(file.Entries[0].Password));
    }

    [Fact]
    public void A_character_that_is_not_valid_makes_the_row_unreadable()
    {
        byte[] row = [.. "a,https://b.example,c,fake"u8, 0xC3, .. ",\n"u8];
        var file = Read([.. Utf8(ChromeHeader), .. row, .. "Example,https://example.com,ada,fake-1,\n"u8, .. row]);
        Assert.Equal((1, 2), (file.Entries.Count, file.Unreadable));

        // The same in UTF-16: the first half of a pair without the second.
        var text = Encoding.Unicode.GetBytes(ChromeHeader + "a,https://b.example,c,fake#,\nExample,https://example.com,ada,fake-🎉,\n");
        text[Array.IndexOf(text, (byte)'#') + 1] = 0xD8;
        file = Read([0xFF, 0xFE, .. text]);
        Assert.Equal((1, 1), (file.Entries.Count, file.Unreadable));
        Assert.Equal("fake-🎉", Text(file.Entries[0].Password));
    }

    [Fact]
    public void Empty_rows_are_ignored()
    {
        var file = Read($"{ChromeHeader}\n,,,,\n\"\",\"\",,,\n\r\nExample,https://example.com,ada,fake-1,\n,\n\n");
        Assert.Equal((1, 0), (file.Entries.Count, file.Unreadable));
        Assert.Equal(0, Read(ChromeHeader).Entries.Count + Read(ChromeHeader.TrimEnd()).Entries.Count);
    }

    [Theory]
    [InlineData(",,login,Name only,,,0,,,", 1, 0)]
    [InlineData(",,LOGIN,Name only,,,0,,,,", 1, 0)]
    [InlineData(",,note,Short row", 1, 0)]
    [InlineData(",,login,Cut off,,,0,https://example.com,ada", 0, 1)]
    [InlineData(",,card,Not in a table,,,0,,,,", 0, 1)]
    [InlineData(",,,No type,,,0,,,,", 0, 1)]
    public void Bitwarden_rows_need_a_type_and_logins_all_their_columns(string row, int entries, int unreadable)
    {
        var file = Read(BitwardenHeader + row);
        Assert.Equal((entries, unreadable), (file.Entries.Count, file.Unreadable));
    }

    [Theory]
    [InlineData("https://a.example", "https://a.example")]
    [InlineData("https://a.example,https://b.example", "https://a.example|https://b.example")]
    [InlineData("a.example,b.example/x", "a.example|b.example/x")]
    [InlineData("https://a.example/?ids=1,2,3", "https://a.example/?ids=1,2,3")]
    [InlineData("https://a.example/?q=x,y z,1.5", "https://a.example/?q=x,y z,1.5")]
    [InlineData("https://a.example,,https://b.example,", "https://a.example|https://b.example")]
    [InlineData("", "")]
    public void A_comma_inside_an_address_does_not_split_it(string uris, string expected) =>
        Assert.Equal(expected, string.Join('|', Single($"{BitwardenHeader},,login,x,,,0,\"{uris}\",ada,fake-1,").Websites));

    [Theory]
    [InlineData("Shop", "https://example.com", "ada", "Shop")]
    [InlineData(" Shop ", "https://example.com", "ada", "Shop")]
    [InlineData("", "https://example.com:8443/login?x=1", "ada", "example.com")]
    [InlineData(" ", "example.com/login", "ada", "example.com")]
    [InlineData("", "", "ada", "ada")]
    [InlineData("", "not an address", "ada", "ada")]
    [InlineData("", "", "", "Untitled")]
    [InlineData("\"Two\nlines\"", "", "", "Two lines")]
    public void The_title_is_the_name_the_host_the_user_or_untitled(string name, string url, string user, string expected) =>
        Assert.Equal(expected, Single(ChromeHeader + $"{name},{url},{user},fake-1,").Title);

    [Theory]
    [InlineData("1600000000000", 2020)]
    [InlineData("", 1)]
    [InlineData("0", 1)]
    [InlineData("-1", 1)]
    [InlineData("soon", 1)]
    [InlineData("1600000000000x", 1)]
    [InlineData("9223372036854775807", 1)]
    [InlineData("99999999999999999999999", 1)]
    // In the future.
    [InlineData("4000000000000", 1)]
    public void A_date_that_makes_no_sense_is_unknown(string time, int year)
    {
        var entry = Single($"url,username,password,httpRealm,formActionOrigin,guid,timeCreated,timeLastUsed,timePasswordChanged\nhttps://example.com,ada,fake-1,,,,{time},{time},{time}");
        Assert.Equal((year, year == 1 ? Now : entry.PasswordChangedUtc), (entry.PasswordChangedUtc.Year, entry.CreatedUtc));
    }

    // JSON

    [Theory]
    [InlineData("", 0)]
    [InlineData("null", 1)]
    [InlineData("5, \"x\", [], [[]], true", 5)]
    [InlineData("{}", 1)]
    [InlineData("""{"name":"No type"}""", 1)]
    [InlineData("""{"type":0},{"type":-1},{"type":1.5},{"type":"1"},{"type":null},{"type":{}},{"type":99999999999}""", 7)]
    [InlineData("""{"type":1,"name":5}""", 1)]
    [InlineData("""{"type":1,"login":5},{"type":1,"login":[]}""", 2)]
    [InlineData("""{"type":1,"login":{"password":5}},{"type":1,"login":{"password":["x"]}}""", 2)]
    [InlineData("""{"type":1,"login":{"uris":5}},{"type":1,"login":{"uris":[5]}},{"type":1,"login":{"uris":{}}}""", 3)]
    [InlineData("""{"type":1,"fields":{}},{"type":1,"fields":[[]]},{"type":1,"fields":[{"value":5}]},{"type":1,"fields":[{"type":"x"}]}""", 4)]
    [InlineData("""{"type":1,"passwordHistory":[{"password":"fake"},{"password":5}]}""", 1)]
    [InlineData("""{"type":1,"login":{"password":"\u0000"}},{"type":1,"name":"\ud800"},{"type":3,"card":{"number":"\udc00"}}""", 3)]
    public void An_item_that_makes_no_sense_is_counted_and_the_others_are_read(string items, int unreadable)
    {
        const string Good = """{"type":1,"name":"Example","login":{"password":"fake-1"}}""";
        var file = Read($$"""{"encrypted":false,"items":[{{Good}}{{(items.Length > 0 ? "," : "")}}{{items}},{{Good}}]}""");
        Assert.Equal((2, unreadable), (file.Entries.Count, file.Unreadable));
        Assert.All(file.Entries, entry => Assert.Equal("fake-1", Text(entry.Password)));
    }

    [Fact]
    public void Bytes_that_are_not_text_make_the_item_unreadable()
    {
        var file = Utf8("""{"encrypted":false,"items":[{"type":1,"login":{"password":"fake-#"}},{"type":1,"name":"Example"}]}""");
        file[Array.IndexOf(file, (byte)'#')] = 0xFF;
        var imported = Read(file);
        Assert.Equal((1, 1), (imported.Entries.Count, imported.Unreadable));
    }

    [Fact]
    public void Missing_and_empty_values_are_fine()
    {
        Assert.Equal("Untitled", Single(Item("\"type\":1")).Title);
        Assert.Equal("Untitled", Single(Item("""
            "type":1,"name":null,"notes":null,"folderId":null,"collectionIds":null,"favorite":null,"fields":null,"passwordHistory":null,"creationDate":null,
            "login":{"uris":null,"username":null,"password":null,"totp":null,"fido2Credentials":null}
            """)).Title);
        Assert.Equal("Untitled", Single(Item("\"type\":1,\"login\":null")).Title);
        Assert.Equal("", Single(Item("\"type\":3,\"card\":null")).Expiry);
        Assert.Equal("", Single(Item("\"type\":2,\"folderId\":\"unknown\"")).Folder);
        Assert.Equal(["https://a.example"], Single(Item("""
            "type":1,"login":{"uris":[{"uri":null},{"uri":" "},{"uri":"https://a.example"},{"match":0},{"uri":"https://a.example"}]}
            """)).Websites);
        Assert.Equal("", Text(Single(Item("""
            "type":2,"fields":[{"name":null,"value":null,"type":0},{}]
            """)).Notes));
        Assert.Equal("Custom field: x", Text(Single(Item("""
            "type":2,"fields":[{"name":null,"value":"x","type":0}]
            """)).Notes));
    }

    [Fact]
    public void Properties_may_come_in_any_order()
    {
        const string Folders = """ "folders":[{"name":"Work","id":"f1"}] """;
        const string Items = """ "items":[{"login":{"password":"fake-1","totp":"x"},"folderId":"f1","name":"Example","unknown":{"a":[1,{"b":2}]},"type":1}] """;
        foreach (var text in new[] { $$"""{{{Items}},{{Folders}}}""", $$"""{"unknown":[[{}]],{{Items}},"encrypted":false,{{Folders}}}""" })
        {
            var file = Read(text);
            Assert.Equal(("Example", "Work", "fake-1", 1), (file.Entries[0].Title, file.Entries[0].Folder, Text(file.Entries[0].Password), file.CodesLeftOut));
        }
    }

    [Fact]
    public void The_password_is_as_old_as_the_item_unless_it_was_changed()
    {
        const string Created = "\"type\":1,\"creationDate\":\"2020-01-01T00:00:00.000Z\"";
        Assert.Equal(2020, Single(Item(Created)).PasswordChangedUtc.Year);
        Assert.Equal(2020, Single(Item("\"passwordHistory\":[]," + Created)).PasswordChangedUtc.Year);
        Assert.Equal(2022, Single(Item("""
            "passwordHistory":[{"lastUsedDate":"2021-06-01T00:00:00Z","password":"a"},{"lastUsedDate":"2022-06-01T02:00:00+02:00","password":"b"},{"lastUsedDate":"2023-01-01T00:00:00Z","password":""}],
            """ + Created)).PasswordChangedUtc.Year);
        Assert.Equal(1, Single(Item("\"type\":1,\"creationDate\":\"yesterday\"")).PasswordChangedUtc.Year);
        Assert.Equal(1, Single(Item("\"type\":1,\"creationDate\":\"2999-01-01T00:00:00Z\"")).PasswordChangedUtc.Year);
    }

    [Theory]
    [InlineData("4111111111111111", "4111111111111111", "")]
    [InlineData("4111 1111-1111 1111", "4111111111111111", "")]
    [InlineData("1234567890123456789", "1234567890123456789", "")]
    [InlineData("12345678901234567890", "", "Card number: 12345678901234567890")]
    [InlineData("4111x", "", "Card number: 4111x")]
    [InlineData("٤١١١", "", "Card number: ٤١١١")]
    [InlineData(" - ", "", "")]
    public void A_card_number_is_digits_or_goes_to_the_notes(string number, string digits, string notes)
    {
        var card = Single(Item($$""" "type":3,"card":{"number":"{{number}}"} """));
        Assert.Equal((digits, notes), (Text(card.CardNumber), Text(card.Notes)));
    }

    [Theory]
    [InlineData("4", "2029", "04/29", "")]
    [InlineData("12", "2099", "12/99", "")]
    [InlineData("04", "29", "04/29", "")]
    [InlineData("", "", "", "")]
    [InlineData("4", "", "", "Expires: 4")]
    [InlineData("", "2029", "", "Expires: 2029")]
    [InlineData("0", "2029", "", "Expires: 0/2029")]
    [InlineData("13", "2029", "", "Expires: 13/2029")]
    [InlineData("4", "1999", "", "Expires: 4/1999")]
    [InlineData("4", "9", "", "Expires: 4/9")]
    [InlineData("April", "2029", "", "Expires: April/2029")]
    public void An_expiry_date_is_a_month_and_a_year_or_goes_to_the_notes(string month, string year, string expiry, string notes)
    {
        var card = Single(Item($$""" "type":3,"card":{"expMonth":"{{month}}","expYear":"{{year}}"} """));
        Assert.Equal((expiry, notes), (card.Expiry, Text(card.Notes)));
    }

    [Theory]
    [InlineData("https://a.example,192.168.0.1", "https://a.example|192.168.0.1")]
    [InlineData("https://a.example/login,192.168.0.1/admin", "https://a.example/login|192.168.0.1/admin")]
    [InlineData("https://a.example/login,localhost", "https://a.example/login|localhost")]
    [InlineData("https://a.example/login,localhost:8080/x", "https://a.example/login|localhost:8080/x")]
    [InlineData("https://a.example/login,nas:8080", "https://a.example/login|nas:8080")]
    [InlineData("https://a.example,nas/admin", "https://a.example|nas/admin")]
    [InlineData("nas:8080,router", "nas:8080|router")]
    // These could just as well be one address.
    [InlineData("https://a.example/Vienna,Austria/map", "https://a.example/Vienna,Austria/map")]
    [InlineData("https://a.example/?ids=1.2,3.4&t=1,12:30", "https://a.example/?ids=1.2,3.4&t=1,12:30")]
    // A pattern.
    [InlineData("^https://a{1,3}", "^https://a{1,3}")]
    public void Addresses_without_a_scheme_are_told_apart_where_that_is_possible(string uris, string expected) =>
        Assert.Equal(expected, string.Join('|', Single($"{BitwardenHeader},,login,x,,,0,\"{uris}\",ada,fake-1,").Websites));

    [Fact]
    public void Websites_that_differ_in_upper_and_lower_case_are_kept() =>
        Assert.Equal(["https://a.example/AbC", "https://a.example/aBc"], Single(Item("""
            "type":1,"login":{"uris":[{"uri":"https://a.example/AbC"},{"uri":"https://a.example/aBc"},{"uri":"https://a.example/AbC"}]}
            """)).Websites);

    // Text on one line

    [Theory]
    [InlineData(" a\tb\r\nc ", "a b  c")]
    [InlineData("a\u2028b\u2029c", "a b c")]
    // Turned around, "gpj.exe" would look like "exe.jpg".
    [InlineData("\u202Egpj.exe", "gpj.exe")]
    [InlineData("a\u200Bb\u00ADc\uFEFFd\u2066e", "abcde")]
    [InlineData("\u200F ada \u200E", "ada")]
    // Joiners stay: Persian and many emoji need them.
    [InlineData("می\u200Cخواهم 👩\u200D💻", "می\u200Cخواهم 👩\u200D💻")]
    public void Names_are_one_line_without_anything_hidden(string text, string expected)
    {
        var login = Single($"{BitwardenHeader}\"{text}\",,login,\"{text}\",,,0,\"{text}\",\"{text}\",fake-1,");
        Assert.Equal((expected, expected, expected), (login.Title, login.Folder, login.User));
        Assert.Equal(expected, login.Websites[0]);
        Assert.Equal(expected, Single(Item($$""" "type":3,"name":"x","card":{"cardholderName":{{System.Text.Json.JsonSerializer.Serialize(text)}}} """)).Holder);
        // What isn't shown on one line stays exactly as it is.
        Assert.Equal(text, Text(Single($"{ChromeHeader}a,https://a.example,ada,\"{text}\",").Password));
        Assert.Equal(text, Text(Single($"{ChromeHeader}a,https://a.example,ada,x,\"{text}\"").Notes));
    }

    [Theory]
    [InlineData("\u200B")]
    [InlineData("\u200D\u200C")]
    [InlineData("\u202E \u2028")]
    [InlineData("\u0301")]
    public void A_title_that_nobody_can_see_counts_as_empty(string title)
    {
        Assert.Equal("a.example", Single($"{ChromeHeader}{title},https://a.example,ada,fake-1,").Title);
        Assert.Equal("Untitled", Single($"{ChromeHeader}{title},,{title},fake-1,").Title);
    }

    // What is left out

    [Fact]
    public void A_code_leaves_a_line_in_the_notes_but_never_its_secret()
    {
        const string Secret = "JBSWY3DPEHPK3PXP";
        foreach (var text in new[]
        {
            Item($$""" "type":1,"name":"Shop","notes":"Mine","login":{"password":"fake-1","totp":"{{Secret}}"} """),
            $"{BitwardenHeader},,login,Shop,Mine,,0,,,fake-1,{Secret}"
        })
        {
            var file = Read(text);
            Assert.Equal("Mine\n\n2-step code not imported", Text(file.Entries[0].Notes));
            Assert.Equal(["Shop"], file.Named(LeftOutKind.Code));
            Assert.DoesNotContain(Secret, Describe(file.Entries));
        }
    }

    [Theory]
    [InlineData("\"type\":1,\"login\":{\"fido2Credentials\":[{\"rpId\":\"a.example\"},{\"rpId\":\"b.example\"}]}", LeftOutKind.Passkey, "Passkey not imported: a.example\nPasskey not imported: b.example")]
    [InlineData("\"type\":1,\"login\":{\"fido2Credentials\":[{}]}", LeftOutKind.Passkey, "")]
    [InlineData("\"type\":1,\"reprompt\":1", LeftOutKind.Reprompt, "")]
    [InlineData("\"type\":3,\"reprompt\":1", LeftOutKind.Reprompt, "")]
    [InlineData("\"type\":1,\"attachments\":[{\"fileName\":\"fake.pdf\"}]", LeftOutKind.Details, "")]
    [InlineData("\"type\":2,\"later\":\"x\"", LeftOutKind.Details, "")]
    [InlineData("\"type\":1,\"login\":{\"later\":{\"a\":1}}", LeftOutKind.Details, "")]
    [InlineData("\"type\":3,\"card\":{\"later\":[1]}", LeftOutKind.Details, "")]
    [InlineData("\"type\":4,\"identity\":{\"firstName\":\"Ada\",\"nested\":{\"a\":1}}", LeftOutKind.Details, "First name: Ada")]
    [InlineData("\"type\":9,\"later\":[{\"a\":1}]", LeftOutKind.Details, "")]
    public void What_an_item_has_no_place_for_is_named(string item, LeftOutKind kind, string notes)
    {
        var file = Read(Item(item + ",\"name\":\"Shop\""));
        Assert.Equal(notes, Text(file.Entries[0].Notes));
        var leftOut = Assert.Single(file.LeftOut);
        Assert.Equal(kind, leftOut.Kind);
        Assert.Equal(["Shop"], leftOut.Names);
    }

    [Theory]
    [InlineData("\"type\":1,\"reprompt\":0,\"later\":null,\"other\":[],\"more\":{},\"last\":\"\",\"no\":false,\"none\":0,\"login\":{\"totp\":\"\",\"fido2Credentials\":[],\"later\":null}")]
    [InlineData("\"type\":1,\"id\":\"x\",\"organizationId\":\"x\",\"key\":\"x\",\"deletedDate\":\"2026-01-01T00:00:00Z\",\"archivedDate\":\"2026-01-01T00:00:00Z\"")]
    [InlineData("\"type\":1,\"login\":{\"httpAuthenticationEnabled\":true,\"autofillOnPageLoad\":true,\"passwordRevisionDate\":\"2026-01-01T00:00:00Z\",\"uris\":[{\"uri\":\"https://a.example\",\"match\":5}]}")]
    [InlineData("\"type\":2,\"secureNote\":{\"type\":0}")]
    public void Nothing_is_said_about_what_is_empty_or_trivial(string item) => Assert.Empty(Read(Item(item)).LeftOut);

    // A driver's licence and a passport, which came after the first six types, and one that isn't there yet.
    [Theory]
    [InlineData("\"type\":7,\"driversLicense\":{\"firstName\":\"Ada\",\"licenseNumber\":\"X0\"}", "First name: Ada\nLicense number: X0")]
    [InlineData("\"type\":8,\"passport\":{\"surname\":\"Example\",\"issueDate\":\"2026-01-01\"}", "Surname: Example\nIssue date: 2026-01-01")]
    [InlineData("\"type\":99,\"later\":{\"count\":12,\"active\":true,\"open\":false,\"empty\":null,\"blank\":\"\"},\"secret\":\"x\"", "Count: 12\nActive: true\nOpen: false\nSecret: x")]
    public void Newer_kinds_of_items_become_notes_with_everything_in_them(string item, string notes)
    {
        var file = Read(Item(item + ",\"name\":\"x\""));
        Assert.Equal((EntryKind.Note, notes), (file.Entries[0].Kind, Text(file.Entries[0].Notes)));
        Assert.Empty(file.LeftOut);
    }

    [Fact]
    public void Unknown_details_of_a_card_go_to_the_notes() =>
        Assert.Equal("Brand: Visa\nPIN: 0000", Text(Single(Item("""
            "type":3,"card":{"brand":"Visa","number":"4111111111111111","pin":"0000","code":null}
            """)).Notes));

    // Bitwarden keeps old values of hidden fields next to the old passwords.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_old_value_of_a_hidden_field_is_no_old_password(bool fieldsFirst)
    {
        const string History = """
            "passwordHistory":[{"lastUsedDate":"2026-06-01T00:00:00Z","password":"PIN: 1234"},{"lastUsedDate":"2021-06-01T00:00:00Z","password":"old-fake"},{"lastUsedDate":"2026-07-01T00:00:00Z","password":"PINK: x"}]
            """;
        const string Fields = """ "fields":[{"name":"PIN","value":"9999","type":1},{"name":"PINK","value":"y","type":0}] """;
        var login = Single(Item($"\"type\":1,\"creationDate\":\"2018-01-01T00:00:00Z\",{(fieldsFirst ? Fields + "," + History : History + "," + Fields)}"));
        // The second one looks like it, but its field isn't hidden.
        Assert.Equal(["PINK: x", "old-fake"], login.OldPasswords.Select(old => Text(old.Password)));
        Assert.Equal("PIN: 9999\nPINK: y\nOld value: PIN: 1234", Text(login.Notes));
        Assert.Equal(new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc), login.PasswordChangedUtc);

        login = Single(Item($$"""
            "type":1,"creationDate":"2018-01-01T00:00:00Z","passwordHistory":[{"lastUsedDate":"2026-06-01T00:00:00Z","password":"PIN: 1234"}],{{Fields}}
            """));
        Assert.Equal((2018, 0), (login.PasswordChangedUtc.Year, login.OldPasswords.Count));
    }

    [Theory]
    [InlineData("\"type\":2,\"notes\":\"Mine\"", "Mine\n\nOld value: PIN: 1234")]
    [InlineData("\"type\":3", "Old value: PIN: 1234")]
    [InlineData("\"type\":4,\"identity\":{\"firstName\":\"Ada\"}", "First name: Ada\nOld value: PIN: 1234")]
    public void The_history_of_cards_notes_and_identities_goes_to_the_notes(string item, string notes)
    {
        var entry = Single(Item(item + ",\"passwordHistory\":[{\"lastUsedDate\":\"2026-06-01T00:00:00Z\",\"password\":\"PIN: 1234\"}]"));
        Assert.Equal(notes, Text(entry.Notes));
        Assert.Empty(entry.OldPasswords);
    }

    [Fact]
    public void Unknown_columns_are_counted_when_there_is_something_in_them()
    {
        var file = Read("type,name,notes,login_uri,login_username,login_password,reprompt,archivedDate,later\n"
            + "login,Shop,,,ada,fake-1,1,2026-01-01,\nlogin,Mail,,,ada,fake-2,0,,x\nnote,Door,,,,,,,x");
        Assert.Equal(["Shop"], file.Named(LeftOutKind.Reprompt));
        Assert.Equal(["Mail", "Door"], file.Named(LeftOutKind.Details));
        Assert.Equal(2, file.LeftOut.Count);

        file = Read("url,username,password,httpRealm,formActionOrigin,guid,timeCreated,timeLastUsed,timePasswordChanged,later\nhttps://a.example,ada,fake-1,Router,https://b.example,{1},1,1,1,x");
        Assert.Equal("Sign-in window: Router", Text(file.Entries[0].Notes));
        Assert.Equal(["a.example"], Assert.Single(file.LeftOut).Names);
    }

    [Fact]
    public void An_unreadable_row_is_named_by_its_title_or_its_place()
    {
        var file = Read($"{BitwardenHeader},,login,Fine,,,0,,ada,fake-1,\n\n,,card,Visa,,,0,,,,\n,,login,Cut off,,,0,,ada\n,,card,\u200B,,,0,,,,\n,,login,a\0,,,0,,ada,fake-1,");
        Assert.Equal(["Visa", "Cut off", "row 6", "row 7"], file.Named(LeftOutKind.Unreadable));

        // The comma has no quotes, so half a password stands where the title should be.
        file = Read("username,password,name,url\nada,fa,ke,Shop,https://a.example");
        Assert.Equal(["row 2"], file.Named(LeftOutKind.Unreadable));
    }

    [Fact]
    public void An_unreadable_item_is_named_by_its_title_or_its_place()
    {
        var file = Read("""{"encrypted":false,"items":[{"type":2},{"type":1,"login":5,"name":"Shop"},5,{"type":0,"name":"\ud800"},{"type":0,"name":""},{"type":0,"name":5}]}""");
        Assert.Equal(["Shop", "item 3", "item 4", "item 5", "item 6"], file.Named(LeftOutKind.Unreadable));
    }

    [Fact]
    public void Only_a_table_from_Bitwarden_has_a_better_version() =>
        Assert.Equal(["import-bitwarden.csv", "import-bitwarden-organisation.csv"], FixtureNames.Where(name => Read(Fixture(name)).IsPartial));

    // Limits

    [Fact]
    public void A_file_has_at_most_32_megabytes()
    {
        var file = new byte[32 * 1024 * 1024 + 1];
        Assert.Equal("This file is too big for a password export. Choose a file of at most 32 MB.", Problem(file));
    }

    [Fact]
    public void A_file_has_at_most_20000_entries()
    {
        const string TooMany = "This file has more than 20,000 entries. Split it into smaller files and import them one by one.";
        const string Row = "a,https://b.example,c,d,\n", JsonItem = "{\"type\":1},";
        string Table(int rows) => ChromeHeader + string.Concat(Enumerable.Repeat(Row, rows));
        string Json(string item, int count) => "{\"encrypted\":false,\"items\":[" + string.Concat(Enumerable.Repeat(item, count)).TrimEnd(',') + "]}";

        Assert.Equal(20_000, Read(Table(20_000)).Entries.Count);
        Assert.Equal(TooMany, Problem(Table(20_001)));
        // Unreadable ones count too, so a file full of rubbish ends early. Empty rows don't.
        Assert.Equal(TooMany, Problem(Table(20_000) + "x"));
        Assert.Equal(20_000, Read(Table(20_000) + new string('\n', 100_000)).Entries.Count);
        Assert.Equal(20_000, Read(Json(JsonItem, 20_000)).Entries.Count);
        Assert.Equal(TooMany, Problem(Json(JsonItem, 20_001)));
        Assert.Equal(TooMany, Problem(Json("0,", 5_000_000)));
        Assert.Equal(TooMany, Problem("{\"folders\":[" + string.Join(',', Enumerable.Range(0, 20_001).Select(i => $"{{\"id\":\"{i}\"}}")) + "],\"items\":[]}"));
    }

    public static TheoryData<string, int> FieldLimits => new()
    {
        { "\"type\":1,\"name\":\"#\"", EntryItems.MaxText },
        { "\"type\":1,\"login\":{\"username\":\"#\"}", EntryItems.MaxText },
        { "\"type\":3,\"card\":{\"cardholderName\":\"#\"}", EntryItems.MaxText },
        { "\"type\":1,\"login\":{\"uris\":[{\"uri\":\"#\"}]}, \"name\":\"x\"", EntryItems.MaxWebsite },
        { "\"type\":1,\"login\":{\"password\":\"#\"}", EntryItems.MaxPassword },
        { "\"type\":1,\"passwordHistory\":[{\"password\":\"#\"}]", EntryItems.MaxPassword },
        { "\"type\":2,\"notes\":\"#\"", EntryItems.MaxNotes },
        { "\"type\":2,\"fields\":[{\"name\":\"x\",\"value\":\"#\"}]", EntryItems.MaxNotes - 3 },
        { "\"type\":2,\"notes\":\"x\",\"fields\":[{\"name\":\"x\",\"value\":\"#\"}]", EntryItems.MaxNotes - 6 },
    };

    [Theory]
    [MemberData(nameof(FieldLimits))]
    public void A_field_that_is_too_long_makes_its_entry_unreadable(string item, int max)
    {
        Single(Item(item.Replace("#", new string('x', max))));
        var file = Read(Item(item.Replace("#", new string('x', max + 1))));
        Assert.Equal((0, 1), (file.Entries.Count, file.Unreadable));
    }

    [Theory]
    [InlineData(0, EntryItems.MaxText)]
    [InlineData(1, EntryItems.MaxWebsite)]
    [InlineData(2, EntryItems.MaxText)]
    [InlineData(3, EntryItems.MaxPassword)]
    [InlineData(4, EntryItems.MaxNotes)]
    public void The_same_limits_hold_for_tables(int column, int max)
    {
        string Row(int length) => ChromeHeader + string.Join(',', Enumerable.Range(0, 5).Select(i => i == column ? new string('x', length) : "x"));
        Single(Row(max));
        Assert.Equal(1, Read(Row(max + 1)).Unreadable);
    }

    [Theory]
    [InlineData("\"type\":1,\"login\":{\"uris\":[#]}", "{\"uri\":\"https://?.example\"},", EntryItems.MaxWebsites)]
    [InlineData("\"type\":1,\"passwordHistory\":[#]", "{\"password\":\"fake-?\"},", EntryItems.MaxOldPasswords)]
    public void A_list_that_is_too_long_makes_its_entry_unreadable(string item, string part, int max)
    {
        string List(int count) => item.Replace("#", string.Concat(Enumerable.Range(0, count).Select(i => part.Replace("?", i.ToString(CultureInfo.InvariantCulture)))).TrimEnd(','));
        Single(Item(List(max)));
        Assert.Equal(1, Read(Item(List(max + 1))).Unreadable);
    }

    // Secrets

    [Fact]
    public void Clear_wipes_every_secret()
    {
        foreach (var name in FixtureNames)
        {
            var file = Read(Fixture(name));
            var secrets = file.Entries.SelectMany(new EntryItems().SecretsOf).Where(secret => secret.Length > 0).ToList();
            Assert.NotEmpty(secrets);
            file.Clear();
            Assert.All(secrets, secret => Assert.DoesNotContain(secret, value => value != 0));
        }
    }

    [Fact]
    public void An_entry_that_is_given_up_leaves_nothing_behind()
    {
        byte[] first = Utf8("fake-1"), second = Utf8("fake-2"), notes = Utf8("fake-3"), number = Utf8("4111"), code = Utf8("123"), old = Utf8("fake-4");
        using (var draft = new ImportDraft(EntryKind.Card, Now))
        {
            draft.Password = first;
            // The same field again.
            draft.Password = second;
            Assert.Equal(new byte[6], first);
            (draft.Notes, draft.CardNumber, draft.SecurityCode) = (notes, number, code);
            draft.AddOldPassword(old, null);
            draft.AddDetail("x"u8, "fake-5"u8);
        }
        Assert.All(new[] { first, second, notes, number, code, old }, secret => Assert.DoesNotContain(secret, value => value != 0));
    }

    [Fact]
    public void A_finished_entry_keeps_its_secrets_and_the_ones_it_replaced_are_wiped()
    {
        byte[] notes = Utf8("fake-1"), number = Utf8("4111 1111"), password = Utf8("fake-2");
        Entry entry;
        using (var draft = new ImportDraft(EntryKind.Card, Now))
        {
            (draft.Notes, draft.CardNumber, draft.Password) = (notes, number, password);
            draft.AddDetail("x"u8, "fake-3"u8);
            entry = draft.Finish();
        }
        Assert.Equal(("fake-1\n\nx: fake-3", "41111111", "fake-2"), (Text(entry.Notes), Text(entry.CardNumber), Text(entry.Password)));
        Assert.All(new[] { notes, number }, secret => Assert.DoesNotContain(secret, value => value != 0));
    }

    [Fact]
    public void A_file_that_is_given_up_half_way_leaves_nothing_behind()
    {
        var (lost, kept) = (Login(), Login());
        using (var list = new ImportList("x")) list.Add(lost, []);
        Assert.All(new EntryItems().SecretsOf(lost), secret => Assert.DoesNotContain(secret, value => value != 0));

        using (var list = new ImportList("x"))
        {
            list.Add(kept, [LeftOutKind.Code]);
            list.AddUnreadable("row 2");
            Assert.Equal((1, 1, 1), list.Finish() is var file ? (file.Entries.Count, file.Unreadable, file.CodesLeftOut) : default);
        }
        Assert.Equal("not-a-real-password"u8, kept.Password);
    }

    [Fact]
    public void Text_put_together_in_pieces_stays_whole_and_ends_wiped()
    {
        var buffer = new SecretBuffer(100);
        for (var i = 0; i < 10; i++) buffer.Append("0123456789"u8);
        Assert.Equal(string.Concat(Enumerable.Repeat("0123456789", 10)), Text(buffer.ToArray()));
        Assert.Throws<FormatException>(() => buffer.Append("x"u8));
        buffer.Dispose();
        Assert.Empty(buffer.ToArray());
    }

    // Hostile files

    // Every file ends in one of two ways: entries that the vault takes and an honest count, or a message for the user.
    private static ImportedFile? TryRead(byte[] file)
    {
        try
        {
            return Read(file);
        }
        catch (IOException ex)
        {
            Assert.Equal(ex.Message, UserText.Describe(ex));
            return null;
        }
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void A_file_cut_off_anywhere_is_refused_or_counted(string name)
    {
        var bytes = Utf8(Fixture(name).TrimEnd());
        var whole = Read(bytes);
        for (var length = 0; length < bytes.Length; length++)
        {
            var file = TryRead(bytes[..length]);
            if (file is null) continue;
            // JSON is only complete with its last brace.
            Assert.EndsWith(".csv", name, StringComparison.Ordinal);
            // Only the row with the cut can differ.
            var complete = Math.Max(0, file.Entries.Count - (file.Unreadable > 0 ? 0 : 1));
            Assert.InRange(file.Entries.Count + file.Unreadable, 0, whole.Entries.Count + (name == "import-firefox.csv" ? 1 : 0));
            Assert.InRange(file.Unreadable, 0, 1);
            Assert.Equal(whole.Entries.Take(complete).Select(entry => Text(entry.Password)), file.Entries.Take(complete).Select(entry => Text(entry.Password)));
        }
    }

    [Fact]
    public void Random_bytes_are_refused()
    {
        var random = new Random(1);
        for (var i = 0; i < 2000; i++)
        {
            var bytes = new byte[random.Next(2000)];
            random.NextBytes(bytes);
            TryRead(bytes);
            TryRead([.. Utf8(ChromeHeader), .. bytes]);
            TryRead([0xFF, 0xFE, .. bytes]);
            TryRead([0xFE, 0xFF, .. bytes]);
            TryRead([(byte)'{', .. bytes]);
        }
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Small_changes_anywhere_do_no_harm(string name)
    {
        byte[] nasty = [0, (byte)'"', (byte)'"', (byte)',', (byte)'\n', (byte)'\r', (byte)'\\', (byte)'{', (byte)'}', (byte)'[', (byte)']', (byte)':', (byte)'0', 0x80, 0xFF, 0xEF, (byte)'u'];
        var random = new Random(2);
        var original = Utf8(Fixture(name));
        for (var i = 0; i < 3000; i++)
        {
            var bytes = original.ToList();
            for (var changes = random.Next(1, 5); changes > 0; changes--)
            {
                var at = random.Next(bytes.Count);
                var end = Math.Min(bytes.Count, at + random.Next(1, 40));
                switch (random.Next(4))
                {
                    case 0: bytes[at] = nasty[random.Next(nasty.Length)]; break;
                    case 1: bytes.Insert(at, nasty[random.Next(nasty.Length)]); break;
                    case 2: bytes.RemoveRange(at, end - at); break;
                    default: bytes.InsertRange(random.Next(bytes.Count), bytes[at..end]); break;
                }
            }
            TryRead([.. bytes]);
        }
    }

    [Fact]
    public void Deep_nesting_is_refused()
    {
        foreach (var depth in new[] { 60, 65, 1000, 5_000_000 })
        {
            var nested = new string('[', depth) + new string(']', depth);
            TryRead(Utf8(nested));
            TryRead(Utf8("{\"encrypted\":false,\"x\":" + nested + ",\"items\":[]}"));
            TryRead(Utf8(Item("\"type\":1,\"login\":{\"x\":" + nested + "}")));
            TryRead(Utf8("{\"encrypted\":false,\"items\":[" + new string('[', depth)));
        }
    }

    // Each is 10 MB of one thing. Anything that isn't linear would take minutes.
    [Fact]
    public void Huge_fields_and_lists_end_quickly()
    {
        const int Size = 10_000_000;
        string Many(string part) => string.Concat(Enumerable.Repeat(part, Size / part.Length)).TrimEnd(',');
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.Equal(1, Read(ChromeHeader + "a,b,c," + new string('x', Size)).Unreadable);
        Assert.Equal(1, Read(ChromeHeader + "a,b,c,\"" + new string('"', Size) + "\"").Unreadable);
        Assert.Empty(Read(ChromeHeader + new string(',', Size)).Entries);
        Assert.Empty(Assert.Single(Read(BitwardenHeader + ",,login,x,,,0,\"" + new string(',', Size) + "\",a,b,").Entries).Websites);
        Assert.Equal(1, Read(BitwardenHeader + ",,login,x,,,0,\"a/" + Many("b,") + "\",a,b,").Unreadable);
        Assert.Single(Read(BitwardenHeader + ",,login,x,,,0,\"" + Many("a.example,") + "\",a,b,").Entries);
        Assert.Equal(Unknown, Problem(new string(',', Size)));
        Assert.Equal(Unknown, Problem(new string('"', Size)));
        Assert.Empty(Read(ChromeHeader + new string('\n', Size)).Entries);

        Assert.Equal(1, Read(Item("\"type\":2,\"notes\":\"" + Many("\\u0041") + "\"")).Unreadable);
        Assert.Equal(1, Read(Item("\"type\":1,\"login\":{\"uris\":[" + Many("{\"uri\":\"a\"},") + "]}")).Unreadable);
        Assert.Equal(1, Read(Item("\"type\":1,\"fields\":[" + Many("{\"name\":\"a\"},") + "]")).Unreadable);
        Assert.Equal(1, Read(Item("\"type\":1,\"passwordHistory\":[" + Many("{\"password\":\"a\"},") + "]")).Unreadable);
        // A long name again and again would fill the memory.
        Assert.Equal(1, Read("{\"collections\":[{\"id\":\"1\",\"name\":\"" + new string('x', Size / 2) + "\"}],\"items\":[{\"type\":1,\"collectionIds\":[" + Many("\"1\",")[..(Size / 2 - 1)] + "]}]}").Unreadable);
        Assert.Single(Read(Item(Many("\"type\":2,"))).Entries);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60), $"It took {watch.Elapsed}.");
    }

    // The real vault

    [Fact]
    public void Everything_imported_can_be_added_to_a_vault_and_is_known_the_second_time()
    {
        var folder = Directory.CreateTempSubdirectory("apexpass-test-").FullName;
        try
        {
            // Stored with a token password cost, because a real one takes about half a second.
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "empty-v3.json"), Path.Combine(folder, "data.vault"));
            using var vault = EntryVault.In(folder);
            vault.Unlock("fake password for tests");

            var expected = new List<string>();
            foreach (var name in FixtureNames)
            {
                var file = Read(Fixture(name));
                Assert.Equal(new ImportResult(file.Entries.Count, 0), vault.AddRange(file.Entries));
                expected.Add(Describe(file.Entries));
                file.Clear();
                Assert.Equal(new ImportResult(0, file.Entries.Count), vault.AddRange(Read(Fixture(name)).Entries));
            }
            Assert.Equal(string.Join('\n', expected), Describe(vault.Items));

            vault.Lock();
            vault.Unlock("fake password for tests");
            Assert.Equal(string.Join('\n', expected), Describe(vault.Items));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_file_that_is_too_big_is_refused_before_it_is_read()
    {
        EntryImport.CheckSize(ImportLimits.MaxFileSize);
        Assert.Contains("too big", Assert.Throws<IOException>(() => EntryImport.CheckSize(ImportLimits.MaxFileSize + 1L)).Message);
    }
}

internal static class LeftOutCounts
{
    extension(ImportedFile file)
    {
        public int Unreadable => file.Named(LeftOutKind.Unreadable).Count;
        public int CodesLeftOut => file.Named(LeftOutKind.Code).Count;
        public IReadOnlyList<string> Named(LeftOutKind kind) => file.LeftOut.SingleOrDefault(leftOut => leftOut.Kind == kind)?.Names ?? [];
    }
}
