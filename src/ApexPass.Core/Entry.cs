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
    [JsonIgnore] public string Subtitle => throw new NotImplementedException();
}

public sealed class OldPassword
{
    public byte[] Password { get; set; } = [];
    public DateTime ReplacedUtc { get; set; }
}
