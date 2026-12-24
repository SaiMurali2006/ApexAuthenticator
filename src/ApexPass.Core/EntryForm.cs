namespace ApexPass.Core;

// The text boxes of the editor.
public sealed record EntryDraft
{
    public EntryKind Kind { get; init; }
    public string Title { get; init; } = "";
    public string Folder { get; init; } = "";
    public bool Favourite { get; init; }
    public string Notes { get; init; } = "";
    public string User { get; init; } = "";
    public string Password { get; init; } = "";
    // One address on each line.
    public string Websites { get; init; } = "";
    public string Holder { get; init; } = "";
    public string CardNumber { get; init; } = "";
    public string Expiry { get; init; } = "";
    public string SecurityCode { get; init; } = "";
}

// What someone typed for an entry. Without any error there is an Entry with secrets of its own.
public sealed class EntryForm
{
    public string? TitleError { get; private init; }
    public string? WebsiteError { get; private init; }
    public string? CardError { get; private init; }
    public string? ExpiryError { get; private init; }
    public Entry? Entry { get; private init; }

    // `existing` is the entry being edited, or null. It is never changed: the result is a copy with the same id.
    // A replaced password moves to OldPasswords.
    public static EntryForm Read(EntryDraft draft, Entry? existing, DateTime nowUtc) => throw new NotImplementedException();

    public static EntryDraft Edit(Entry entry) => throw new NotImplementedException();
}
