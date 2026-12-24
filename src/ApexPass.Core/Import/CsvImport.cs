using System.Buffers.Text;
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
        public string? Created { get; init; }
        public string? PasswordChanged { get; init; }
    }

    // These four write the same file.
    private static readonly Layout Chromium = new("Chrome, Edge, Brave or Opera", "url", "username", "password") { Name = "name", Notes = "note" };

    private static readonly Layout Firefox = new("Firefox", "url", "username", "password") { Created = "timecreated", PasswordChanged = "timepasswordchanged" };

    private static readonly Layout Bitwarden = new("Bitwarden", "login_uri", "login_username", "login_password")
    {
        Name = "name", Notes = "notes", Type = "type", Folder = "folder", Favourite = "favorite", Fields = "fields", Code = "login_totp"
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

        using var list = new ImportList(layout.Source);
        while (row.Read())
        {
            if (row.IsLost) throw ImportProblem.Damaged();
            if (row.IsEmpty || layout == Firefox && row.Text(Column(header, layout.Url)) == FirefoxAccount) continue;
            var entry = ReadRow(row, header, layout, nowUtc, out var hadCode);
            list.Add(entry, hadCode);
        }
        return list.Finish();
    }

    // Other password managers use some of the same names. Only a file whose columns are all known is taken, so nothing gets lost unnoticed.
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

    // Null when the row can't be used.
    private static Entry? ReadRow(CsvReader row, string[] header, Layout layout, DateTime nowUtc, out bool hadCode)
    {
        hadCode = false;
        // An extra column means that a comma had no quotes around it, so the values are in the wrong places.
        if (row.IsBroken || row.Count > header.Length) return null;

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
            if (isLogin)
            {
                var url = row.Text(Of(layout.Url));
                foreach (var address in layout.Type is null ? [url] : SplitAddresses(url)) draft.AddWebsite(address);
                draft.User = row.Text(Of(layout.User));
                draft.Password = row.Bytes(Of(layout.Password));
                draft.Created = ReadTime(row.Bytes(Of(layout.Created)));
                draft.PasswordChanged = ReadTime(row.Bytes(Of(layout.PasswordChanged)));
                hadCode = HasText(row, Of(layout.Code));
                // A browser always knows at least one of these. A name alone is the start of a broken row.
                if (layout.Type is null && url.Length == 0 && row.Text(Of(layout.User)).Length == 0 && !HasText(row, Of(layout.Password))) return null;
            }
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
        var start = 0;
        for (var comma = text.IndexOf(','); comma >= 0; comma = text.IndexOf(',', comma + 1))
        {
            if (!StartsAddress(text.AsSpan(comma + 1))) continue;
            addresses.Add(text[start..comma]);
            start = comma + 1;
        }
        addresses.Add(text[start..]);
        return addresses;
    }

    // "https://..." or something like "example.com/login", up to the next comma.
    private static bool StartsAddress(ReadOnlySpan<char> text)
    {
        if (text.IndexOf(',') is >= 0 and var comma) text = text[..comma];
        if (text.Contains("://", StringComparison.Ordinal)) return true;
        var host = text.Trim();
        if (host.IndexOfAny("/:?#") is >= 0 and var end) host = host[..end];
        var ending = host[(host.LastIndexOf('.') + 1)..];
        return ending.Length >= 2 && ending.Length < host.Length && !ending.ContainsAnyInRange('0', '9') && Uri.CheckHostName(host.ToString()) == UriHostNameType.Dns;
    }
}
