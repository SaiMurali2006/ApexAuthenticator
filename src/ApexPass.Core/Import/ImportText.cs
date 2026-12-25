using System.Globalization;
using Apex.App;
using Apex.Vault;

namespace ApexPass.Core;

// What the app says around an import. The file can be the only copy of what was left out, so that decides whether to delete it.
public static class ImportText
{
    private const int ShownNames = 3, ShownCharacters = 40;

    // Null when there is something to import.
    public static string? FindProblem(ImportedFile file, string fileName) => file switch
    {
        { Entries.Count: > 0 } => null,
        { LeftOut.Count: 0 } => $"There are no passwords in {fileName}.",
        _ => $"Nothing in {fileName} can be read. Export your passwords again and choose the new file."
    };

    public static string Question(ImportedFile file) => file.Entries.Count == 1 ? "Import 1 item?" : $"Import {file.Entries.Count} items?";

    public static string Before(ImportedFile file)
    {
        var text = $"The file is from {file.Source}.";
        if (file.IsPartial) text += " Its JSON export would also bring cards, identities and old passwords.";
        if (file.LeftOut.Count > 0) text += "\n\nThis stays out:" + List(file.LeftOut, names => names.Count.ToString(CultureInfo.CurrentCulture));
        if (file.LeftOut.Any(leftOut => leftOut.Kind == LeftOutKind.Code)) text += "\n\nKeep 2-step codes in ApexAuth, apart from your passwords.";
        return text;
    }

    public static string After(ImportedFile file, ImportResult result, string fileName)
    {
        var text = UserText.Describe(result, ApexPassApp.Identity.Item);
        // Asking again is a setting. Nobody has to keep a file full of passwords for it.
        var lost = file.LeftOut.Where(leftOut => leftOut.Kind != LeftOutKind.Reprompt).ToList();
        return lost.Count == 0
            ? $"{text}\n\nThe file {fileName} still holds all its passwords without protection. Delete it, and empty the recycle bin."
            : $"{text}\n\nThis was left out:{List(lost, Name)}\n\nKeep the file {fileName} until you have taken care of that. It holds your passwords without protection, so delete it afterwards and empty the recycle bin.";
    }

    private static string List(IEnumerable<LeftOut> leftOuts, Func<IReadOnlyList<string>, string> describe) =>
        string.Concat(leftOuts.Select(leftOut => $"\n• {LabelOf(leftOut.Kind)}: {describe(leftOut.Names)}"));

    private static string LabelOf(LeftOutKind kind) => kind switch
    {
        LeftOutKind.Unreadable => "Can't be read",
        LeftOutKind.Code => "2-step codes",
        LeftOutKind.Passkey => "Passkeys",
        LeftOutKind.Reprompt => "Asking for the master password again",
        _ => "Details that ApexPass doesn't know"
    };

    // "Shop, Bank and Mail", or "Shop, Bank, Mail and 12 more".
    private static string Name(IReadOnlyList<string> names)
    {
        var shown = names.Take(ShownNames).Select(Shorten).ToList();
        if (names.Count > ShownNames) shown.Add($"{names.Count - ShownNames} more");
        return shown.Count == 1 ? shown[0] : $"{string.Join(", ", shown.SkipLast(1))} and {shown[^1]}";
    }

    // Never through the middle of an emoji.
    private static string Shorten(string name)
    {
        var text = new StringInfo(name);
        return text.LengthInTextElements <= ShownCharacters ? name : text.SubstringByTextElements(0, ShownCharacters).TrimEnd() + "…";
    }
}
