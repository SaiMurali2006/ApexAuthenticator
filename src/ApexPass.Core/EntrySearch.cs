namespace ApexPass.Core;

// What the row under the search box selects. The default shows everything.
public sealed record EntryFilter(EntryKind? Kind = null, bool Favourites = false, string? Folder = null);

public static class EntrySearch
{
    // Every word has to be somewhere in the title, user, websites, folder or card holder. Secrets and notes are never searched.
    public static bool Matches(Entry entry, string search, EntryFilter filter) => throw new NotImplementedException();

    // Sorted, without repeats and without the empty one.
    public static IReadOnlyList<string> Folders(IEnumerable<Entry> entries) => throw new NotImplementedException();
}
