namespace ApexPass.Core;

// What a file from another password manager holds. The caller adds the entries to the vault and then wipes them with Clear.
// CodesLeftOut counts entries that also had a 2-step code. ApexPass doesn't keep those: they belong in ApexAuth.
public sealed record ImportedFile(string Source, IReadOnlyList<Entry> Entries, int Unreadable, int CodesLeftOut)
{
    public void Clear() => throw new NotImplementedException();
}

public static class EntryImport
{
    // Reads exports of Chrome, Edge, Brave, Opera, Firefox and Bitwarden, told apart by their content.
    // Throws IOException with a message for the user when the file is something else.
    public static ImportedFile Read(byte[] file) => throw new NotImplementedException();
}
