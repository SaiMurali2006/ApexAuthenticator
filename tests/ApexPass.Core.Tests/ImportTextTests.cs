using Apex.Vault;
using static ApexPass.Core.Tests.TestEntries;

namespace ApexPass.Core.Tests;

public sealed class ImportTextTests
{
    private static ImportedFile File(int entries, params LeftOut[] leftOut) => new("Bitwarden", [.. Enumerable.Range(0, entries).Select(i => Login($"Entry {i}"))], leftOut);

    private static LeftOut Out(LeftOutKind kind, params string[] names) => new(kind, names);

    private static string Lines(string text) => text.ReplaceLineEndings("\n");

    [Fact]
    public void Nothing_to_import_says_why()
    {
        Assert.Null(ImportText.FindProblem(File(1, Out(LeftOutKind.Unreadable, "x")), "a.csv"));
        Assert.Equal("There are no passwords in a.csv.", ImportText.FindProblem(File(0), "a.csv"));
        Assert.Equal("Nothing in a.csv can be read. Export your passwords again and choose the new file.", ImportText.FindProblem(File(0, Out(LeftOutKind.Unreadable, "x")), "a.csv"));
    }

    [Fact]
    public void The_question_has_the_number_of_items()
    {
        Assert.Equal("Import 1 item?", ImportText.Question(File(1)));
        Assert.Equal("Import 12 items?", ImportText.Question(File(12)));
    }

    [Fact]
    public void Before_importing_it_says_where_the_file_is_from_and_how_much_stays_out()
    {
        Assert.Equal("The file is from Bitwarden.", ImportText.Before(File(1)));
        Assert.Equal("The file is from Bitwarden. Its JSON export would also bring cards, identities and old passwords.", ImportText.Before(File(1) with { IsPartial = true }));
        Assert.Equal("The file is from Bitwarden.\n\nThis stays out:\n• Asking for the master password again: 1", ImportText.Before(File(1, Out(LeftOutKind.Reprompt, "x"))));
        Assert.Equal(
            Lines("""
            The file is from Bitwarden.

            This stays out:
            • Can't be read: 2
            • 2-step codes: 1
            • Passkeys: 3
            • Asking for the master password again: 1
            • Details that ApexPass doesn't know: 1

            Keep 2-step codes in ApexAuth, apart from your passwords.
            """),
            ImportText.Before(File(1, Out(LeftOutKind.Unreadable, "a", "b"), Out(LeftOutKind.Code, "a"), Out(LeftOutKind.Passkey, "a", "b", "c"), Out(LeftOutKind.Reprompt, "a"), Out(LeftOutKind.Details, "a"))));
    }

    [Fact]
    public void The_file_may_only_go_when_nothing_was_left_out()
    {
        // Asking for the master password again is only a setting.
        foreach (var file in new[] { File(3), File(3, Out(LeftOutKind.Reprompt, "Shop")) })
            Assert.Equal(
                "3 items added.\n\nThe file a.csv still holds all its passwords without protection. Delete it, and empty the recycle bin.",
                ImportText.After(file, new ImportResult(3, 0), "a.csv"));

        foreach (var kind in Enum.GetValues<LeftOutKind>().Where(kind => kind != LeftOutKind.Reprompt))
        {
            var text = ImportText.After(File(3, Out(kind, "Shop")), new ImportResult(2, 1), "a.csv");
            Assert.StartsWith("2 added, 1 already in your list.\n\nThis was left out:\n• ", text);
            Assert.EndsWith(
                ": Shop\n\nKeep the file a.csv until you have taken care of that. It holds your passwords without protection, so delete it afterwards and empty the recycle bin.", text);
        }
    }

    [Theory]
    [InlineData("A", "A")]
    [InlineData("A|B", "A and B")]
    [InlineData("A|B|C", "A, B and C")]
    [InlineData("A|B|C|D", "A, B, C and 1 more")]
    [InlineData("A|B|C|D|E|F", "A, B, C and 3 more")]
    public void A_few_names_are_enough(string names, string expected) =>
        Assert.Contains($"\n• 2-step codes: {expected}\n", ImportText.After(File(1, Out(LeftOutKind.Code, names.Split('|'))), new ImportResult(1, 0), "a.csv"));

    [Fact]
    public void Long_names_are_cut_between_characters()
    {
        string Shown(string name) => ImportText.After(File(1, Out(LeftOutKind.Code, name)), new ImportResult(1, 0), "a.csv").Split("codes: ")[1].Split('\n')[0];
        Assert.Equal(new string('x', 40), Shown(new string('x', 40)));
        Assert.Equal(new string('x', 40) + "…", Shown(new string('x', 41)));
        Assert.Equal(new string('x', 39) + "👩‍💻…", Shown(new string('x', 39) + "👩‍💻👩‍💻"));
        Assert.Equal(new string('x', 39) + "…", Shown(new string('x', 39) + " yz"));
    }

    // From a real file to the last message.
    [Fact]
    public void A_whole_import()
    {
        var file = EntryImport.Read(Utf8("""
            {"encrypted":false,"items":[
              {"type":1,"name":"Shop","reprompt":1,"login":{"password":"fake-1","totp":"JBSWY3DPEHPK3PXP"}},
              {"type":1,"name":"Mail","login":{"password":"fake-2","fido2Credentials":[{"rpId":"mail.example"}]}},
              {"type":1,"login":5}
            ]}
            """));
        Assert.Equal(
            Lines("""
            2 items added.

            This was left out:
            • Can't be read: item 3
            • 2-step codes: Shop
            • Passkeys: Mail

            Keep the file export.json until you have taken care of that. It holds your passwords without protection, so delete it afterwards and empty the recycle bin.
            """),
            ImportText.After(file, new ImportResult(2, 0), "export.json"));
    }
}
