using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;

namespace ApexPass.Core;

// Exports of browsers and of Bitwarden with one entry on each row.
internal static class CsvImport
{
    // Which column holds what. Null for what a format doesn't have.
    private sealed record Layout(string Source, string Url, string User, string Password)
    {
        public string? Name { get; init; }
        public string? Notes { get; init; }
        public string? Type { get; init; }
        public string? Folder { get; init; }
        public string? Favourite { get; init; }
        public string? Fields { get; init; }
        public string? Code { get; init; }
        public string? Reprompt { get; init; }
        public string? Realm { get; init; }
        public string? Created { get; init; }
        public string? PasswordChanged { get; init; }
        // Not worth telling anyone about.
        public string[] Ignored { get; init; } = [];

        public bool Knows(string column) =>
            new[] { Url, User, Password, Name, Notes, Type, Folder, Favourite, Fields, Code, Reprompt, Realm, Created, PasswordChanged }.Contains(column) || Ignored.Contains(column);
    }

    // These four write the same file.
    private static readonly Layout Chromium = new("Chrome, Edge, Brave or Opera", "url", "username", "password") { Name = "name", Notes = "note" };

    // The realm is what a site or router calls itself when the browser itself asks for the password.
    // Ignored: the address that the form sends the password to, Firefox's own number, and the day of the last use.
    private static readonly Layout Firefox = new("Firefox", "url", "username", "password")
    {
        Realm = "httprealm", Created = "timecreated", PasswordChanged = "timepasswordchanged", Ignored = ["formactionorigin", "guid", "timelastused"]
    };

    // Ignored: whether it was in Bitwarden's archive.
    private static readonly Layout Bitwarden = new("Bitwarden", "login_uri", "login_username", "login_password")
    {
        Name = "name", Notes = "notes", Type = "type", Folder = "folder", Favourite = "favorite", Fields = "fields", Code = "login_totp", Reprompt = "reprompt", Ignored = ["archiveddate"]
    };

    // An organisation has collections instead of folders.
    private static readonly Layout BitwardenOrganisation = Bitwarden with { Folder = "collections" };

    // Firefox keeps the keys of its own sync account among the passwords. Its password list doesn't show them either.
    private const string FirefoxAccount = "chrome://FirefoxAccounts";

    public static ImportedFile Read(ReadOnlySpan<byte> file, DateTime nowUtc)
    {
        var row = new CsvReader(file);
        if (!row.Read() || row.IsLost || row.IsBroken || row.Count > CsvReader.MaxColumns) throw ImportProblem.Unknown();
        var header = new string[row.Count];
        for (var i = 0; i < header.Length; i++) header[i] = row.Text(i).Trim().ToLowerInvariant();
        var layout = FindLayout(header) ?? throw ImportProblem.Unknown();
        var unknown = Enumerable.Range(0, header.Length).Where(column => !layout.Knows(header[column])).ToArray();

        // Bitwarden leaves out what doesn't fit into a table.
        using var list = new ImportList(layout.Source) { IsPartial = layout.Type is not null };
        // Counted as a spreadsheet shows them, so the header is row 1.
        for (var number = 2; row.Read(); number++)
        {
            if (row.IsLost) throw ImportProblem.Damaged();
            if (row.IsEmpty || layout == Firefox && row.Text(Column(header, layout.Url)) == FirefoxAccount) continue;
            if (ReadRow(row, header, unknown, layout, nowUtc, out var leftOut) is { } entry) list.Add(entry, leftOut);
            else list.AddUnreadable(NameOf(row, header, layout) ?? string.Create(CultureInfo.InvariantCulture, $"row {number}"));
        }
        return list.Finish();
    }

    // Other password managers use some of the same names. A browser's columns are all known. Firefox and Bitwarden may add more, which are counted as left out.
    private static Layout? FindLayout(string[] header)
    {
        var columns = header.ToHashSet();
        if (columns.Count != header.Length) return null;
        if (columns.IsSupersetOf(["url", "username", "password", "httprealm", "formactionorigin"])) return Firefox;
        if (columns.IsSupersetOf(["type", "name", "notes", "login_uri", "login_username", "login_password"])) return columns.Contains("collections") ? BitwardenOrganisation : Bitwarden;
        columns.Remove("note");
        return columns.SetEquals(["name", "url", "username", "password"]) ? Chromium : null;
    }

    private static int Column(string[] header, string? name) => Array.IndexOf(header, name);

    // An extra column means that a comma had no quotes around it, so the values are in the wrong places.
    private static bool IsShifted(CsvReader row, string[] header) => row.IsBroken || row.Count > header.Length;

    // What to call a row that can't be used. Null without a title, and when another value, such as a password, could be in its place.
    private static string? NameOf(CsvReader row, string[] header, Layout layout) =>
        !IsShifted(row, header) && ImportDraft.Line(row.Text(Column(header, layout.Name))) is var name && ImportDraft.IsVisible(name) ? name : null;

    // Null when the row can't be used.
    private static Entry? ReadRow(CsvReader row, string[] header, int[] unknown, Layout layout, DateTime nowUtc, out IReadOnlySet<LeftOutKind> leftOut)
    {
        leftOut = new HashSet<LeftOutKind>();
        if (IsShifted(row, header)) return null;

        var type = layout.Type is null ? "login" : row.Text(Of(layout.Type)).Trim().ToLowerInvariant();
        if (type is not ("login" or "note")) return null;
        var isLogin = type == "login";
        // Columns may be missing at the end, but a login that stops before its password was cut off.
        if (isLogin && row.Count <= Of(layout.Password)) return null;

        using var draft = new ImportDraft(isLogin ? EntryKind.Login : EntryKind.Note, nowUtc);
        var fields = row.Bytes(Of(layout.Fields));
        try
        {
            draft.Title = row.Text(Of(layout.Name));
            draft.Folder = row.Text(Of(layout.Folder));
            draft.Favourite = row.Text(Of(layout.Favourite)).Trim() == "1";
            draft.Notes = row.Bytes(Of(layout.Notes));
            draft.AddLines(fields);
            if (row.Text(Of(layout.Reprompt)).Trim() is not ("" or "0")) draft.LeaveOut(LeftOutKind.Reprompt);
            foreach (var column in unknown)
                if (HasText(row, column)) draft.LeaveOut(LeftOutKind.Details);
            if (isLogin)
            {
                var url = row.Text(Of(layout.Url));
                foreach (var address in layout.Type is null ? [url] : SplitAddresses(url)) draft.AddWebsite(address);
                draft.User = row.Text(Of(layout.User));
                draft.Password = row.Bytes(Of(layout.Password));
                draft.Created = ReadTime(row.Bytes(Of(layout.Created)));
                draft.PasswordChanged = ReadTime(row.Bytes(Of(layout.PasswordChanged)));
                if (HasText(row, Of(layout.Realm))) draft.AddDetail("Sign-in window"u8, row.Bytes(Of(layout.Realm)));
                if (HasText(row, Of(layout.Code))) draft.LeaveOutCode();
                // A browser always knows at least one of these. A name alone is the start of a broken row.
                if (layout.Type is null && url.Length == 0 && row.Text(Of(layout.User)).Length == 0 && !HasText(row, Of(layout.Password))) return null;
            }
            leftOut = draft.LeftOut;
            return draft.Finish();
        }
        catch (FormatException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(fields);
        }

        int Of(string? name) => Column(header, name);
    }

    private static bool HasText(CsvReader row, int column)
    {
        var bytes = row.Bytes(column);
        CryptographicOperations.ZeroMemory(bytes);
        return bytes.Length > 0;
    }

    // Milliseconds since 1970.
    private static DateTime? ReadTime(ReadOnlySpan<byte> text) =>
        Utf8Parser.TryParse(text, out long milliseconds, out var used) && used == text.Length && milliseconds is > 0 and < 253_402_300_800_000
            ? DateTime.UnixEpoch.AddMilliseconds(milliseconds) : null;

    // Bitwarden puts a comma between addresses, but an address can hold a comma itself: "https://maps.example/@48.2,16.3,https://example.com".
    private static List<string> SplitAddresses(string text)
    {
        var addresses = new List<string>();
        var (start, isFirst) = (0, true);
        for (var comma = text.IndexOf(','); comma >= 0; comma = text.IndexOf(',', comma + 1))
        {
            if (comma > start)
            {
                if (!(isFirst && IsHostOnly(text.AsSpan(start, comma - start))) && !StartsAddress(text.AsSpan(comma + 1)))
                {
                    isFirst = false;
                    continue;
                }
                addresses.Add(text[start..comma]);
            }
            (start, isFirst) = (comma + 1, true);
        }
        addresses.Add(text[start..]);
        return addresses;
    }

    // "https://example.com" or "nas:8080". There is no path that a comma could belong to.
    private static bool IsHostOnly(ReadOnlySpan<char> address)
    {
        if (address.IndexOf("://") is >= 0 and var scheme) address = address[(scheme + 3)..];
        return TryReadHost(address.Trim(), out _, out _);
    }

    // "https://..." or something like "example.com/login", "192.168.0.1" or "nas:8080", up to the next comma.
    // "nas/admin" is left alone: behind a path it can just as well be the rest of it, as in "https://maps.example/Vienna,Austria/map".
    private static bool StartsAddress(ReadOnlySpan<char> text)
    {
        if (text.IndexOf(',') is >= 0 and var comma) text = text[..comma];
        if (text.Contains("://", StringComparison.Ordinal)) return true;
        text = text.Trim();
        if (text.IndexOfAny("/?#") is >= 0 and var end) text = text[..end];
        if (!TryReadHost(text, out var host, out var hasPort)) return false;
        if (Uri.CheckHostName(host) == UriHostNameType.IPv4) return host.Count(c => c == '.') == 3;
        if (hasPort || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return host.Any(char.IsLetter);
        var ending = host[(host.LastIndexOf('.') + 1)..];
        return ending.Length >= 2 && ending.Length < host.Length && !ending.Any(char.IsAsciiDigit);
    }

    // Takes a name or an IPv4 address, with or without a port.
    private static bool TryReadHost(ReadOnlySpan<char> text, out string host, out bool hasPort)
    {
        hasPort = text.LastIndexOf(':') is >= 0 and var colon && ushort.TryParse(text[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out _);
        host = (hasPort ? text[..text.LastIndexOf(':')] : text).ToString();
        return Uri.CheckHostName(host) is UriHostNameType.Dns or UriHostNameType.IPv4;
    }
}
