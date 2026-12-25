using System.Globalization;

namespace ApexPass.Core;

// What the row under the search box selects. The default shows everything.
public sealed record EntryFilter(EntryKind? Kind = null, string? Folder = null);

public static class EntrySearch
{
    // Every word has to be somewhere in the title, user, websites, folder or card holder. Secrets and notes are never searched.
    public static bool Matches(Entry entry, string search, EntryFilter filter)
    {
        if (filter.Kind is { } kind && entry.Kind != kind) return false;
        if (filter.Folder is { } folder && !IgnoringCase.Equals(entry.Folder, folder)) return false;

        string[] texts = [entry.Title, entry.User, entry.Folder, entry.Holder, .. entry.Websites];
        // Without a separator, Split takes every kind of space.
        return search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).All(word => texts.Any(text => Contains(text, word)));
    }

    // Favourites first, then by title. The user name and the id decide between equal titles, so the order never changes by itself.
    public static IReadOnlyList<Entry> Sorted(IEnumerable<Entry> entries) =>
        [.. entries.OrderByDescending(entry => entry.Favourite).ThenBy(entry => entry.Title, IgnoringCase).ThenBy(entry => entry.User, IgnoringCase).ThenBy(entry => entry.Id)];

    // Sorted, without repeats and without the empty one.
    public static IReadOnlyList<string> Folders(IEnumerable<Entry> entries) =>
        [.. entries.Select(entry => entry.Folder).Where(folder => !string.IsNullOrWhiteSpace(folder)).Distinct(IgnoringCase).Order(IgnoringCase)];

    private static StringComparer IgnoringCase => StringComparer.CurrentCultureIgnoreCase;

    // "cafe" finds "Café". The second try is for Turkish, where "i" isn't the small letter of "I".
    private static bool Contains(string text, string word) =>
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0
        || text.Contains(word, StringComparison.OrdinalIgnoreCase);
}
