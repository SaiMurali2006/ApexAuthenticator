using System.Text;
using System.Text.Json.Serialization;

namespace ApexPass.Core;

public enum EntryKind { Login, Card, Note }

// One thing in the vault. The JSON inside the vault has exactly these fields, so a change here changes the file format.
// Everything secret is UTF-8 in a byte[], so the vault can wipe it.
public sealed class Entry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public EntryKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Folder { get; set; } = "";
    public bool Favourite { get; set; }
    public byte[] Notes { get; set; } = [];

    // Logins
    public string User { get; set; } = "";
    public byte[] Password { get; set; } = [];
    public List<string> Websites { get; set; } = [];
    // Newest first.
    public List<OldPassword> OldPasswords { get; set; } = [];
    // default (year 1) when nobody knows, as after an import from a file without dates. Never show that one.
    public DateTime PasswordChangedUtc { get; set; } = DateTime.UtcNow;

    // Cards
    public string Holder { get; set; } = "";
    public byte[] CardNumber { get; set; } = [];
    public byte[] SecurityCode { get; set; } = [];
    // "MM/YY", or empty.
    public string Expiry { get; set; } = "";

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ChangedUtc { get; set; } = DateTime.UtcNow;

    // The second line in the list. Never a secret: a card shows at most its last four digits.
    [JsonIgnore] public string Subtitle => Kind switch
    {
        EntryKind.Login => User.Length > 0 || Websites.Count == 0 ? User : WebAddress.HostOf(Websites[0]),
        EntryKind.Card => CardNumber.Length >= 8 && EntryItems.IsDigits(CardNumber) ? "•••• " + Encoding.ASCII.GetString(CardNumber.AsSpan()[^4..]) : Holder,
        _ => Folder
    };
}

public sealed class OldPassword
{
    public byte[] Password { get; set; } = [];
    public DateTime ReplacedUtc { get; set; }
}

// A website as someone typed it: a whole address, or only a host such as example.com.
internal static class WebAddress
{
    public static bool IsValid(string website) => Parse(website) is not null;

    // Without a user name or password that is part of the address. Empty when there is no host.
    public static string HostOf(string website) => Parse(website)?.Host ?? "";

    private static Uri? Parse(string website)
    {
        if (website.Any(character => char.IsWhiteSpace(character) || char.IsControl(character))) return null;
        // An address can also hold a second one, as in example.com/login?next=https://example.org.
        var end = website.IndexOf("://", StringComparison.Ordinal);
        var hasScheme = end > 0 && Uri.CheckSchemeName(website[..end]);
        return Uri.TryCreate(hasScheme ? website : "https://" + website, UriKind.Absolute, out var address) && (address.Host.Length > 0 || address.AbsolutePath.Trim('/').Length > 0)
            ? address : null;
    }
}
