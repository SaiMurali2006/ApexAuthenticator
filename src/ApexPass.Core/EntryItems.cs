using System.Text.Unicode;
using Apex.Vault;

namespace ApexPass.Core;

internal sealed class EntryItems : VaultItems<Entry>
{
    // Far above what anyone needs. Texts and websites are counted in characters, secrets in bytes.
    public const int MaxText = 1_000, MaxWebsite = 5_000, MaxWebsites = 100;
    public const int MaxPassword = 10_000, MaxNotes = 100_000, MaxOldPasswords = 100;
    public const int MaxCardDigits = 19, MaxCodeDigits = 4;

    public override string ListName => "entries";

    public override Guid IdOf(Entry entry) => entry.Id;

    public override IEnumerable<byte[]> SecretsOf(Entry entry) =>
        [entry.Notes, entry.Password, entry.CardNumber, entry.SecurityCode, .. entry.OldPasswords.Select(old => old.Password)];

    public override Entry Copy(Entry entry, Guid id)
    {
        var copy = new Entry { Id = id };
        Assign(copy, entry);
        copy.Notes = entry.Notes.ToArray();
        copy.Password = entry.Password.ToArray();
        copy.Websites = [.. entry.Websites];
        copy.OldPasswords = [.. entry.OldPasswords.Select(Copy)];
        copy.CardNumber = entry.CardNumber.ToArray();
        copy.SecurityCode = entry.SecurityCode.ToArray();
        return copy;
    }

    public static OldPassword Copy(OldPassword old) => new() { Password = old.Password.ToArray(), ReplacedUtc = old.ReplacedUtc };

    // The vault only passes a `source` that it made itself and then drops, so the lists can move over like the arrays.
    public override void Assign(Entry target, Entry source)
    {
        target.Kind = source.Kind;
        target.Title = source.Title;
        target.Folder = source.Folder;
        target.Favourite = source.Favourite;
        target.Notes = source.Notes;
        target.User = source.User;
        target.Password = source.Password;
        target.Websites = source.Websites;
        target.OldPasswords = source.OldPasswords;
        target.PasswordChangedUtc = source.PasswordChangedUtc;
        target.Holder = source.Holder;
        target.CardNumber = source.CardNumber;
        target.SecurityCode = source.SecurityCode;
        target.Expiry = source.Expiry;
        target.CreatedUtc = source.CreatedUtc;
        target.ChangedUtc = source.ChangedUtc;
    }

    // More lenient than EntryForm: an imported card may have a number that no bank would give out.
    public override void Validate(Entry entry)
    {
        if (entry is not { Websites.Count: <= MaxWebsites, OldPasswords.Count: <= MaxOldPasswords }
            || !Enum.IsDefined(entry.Kind)
            || string.IsNullOrWhiteSpace(entry.Title)
            || new[] { entry.Title, entry.Folder, entry.User, entry.Holder }.Any(text => text is not { Length: <= MaxText })
            || entry.Websites.Any(website => website is not { Length: <= MaxWebsite })
            || !IsText(entry.Notes, MaxNotes)
            || !IsText(entry.Password, MaxPassword)
            || entry.OldPasswords.Any(old => !IsText(old?.Password, MaxPassword))
            || entry.CardNumber is not { Length: <= MaxCardDigits } || !IsDigits(entry.CardNumber)
            || entry.SecurityCode is not { Length: <= MaxCodeDigits } || !IsDigits(entry.SecurityCode)
            || !IsExpiry(entry.Expiry))
        {
            throw new ArgumentException("The entry has missing or unsupported values.");
        }
    }

    // Only skips what adds nothing: a card with a new expiry date or a login with another old password is kept.
    public override bool AreSame(Entry a, Entry b) =>
        a.Kind == b.Kind && a.Title == b.Title && a.User == b.User && a.Holder == b.Holder && a.Expiry == b.Expiry
        && a.Websites.SequenceEqual(b.Websites)
        && a.OldPasswords.Count == b.OldPasswords.Count
        && SecretsOf(a).Zip(SecretsOf(b)).All(pair => pair.First.AsSpan().SequenceEqual(pair.Second));

    public override int HashOf(Entry entry)
    {
        var hash = new HashCode();
        hash.Add((entry.Kind, entry.Title, entry.User, entry.Holder, entry.Expiry));
        foreach (var website in entry.Websites) hash.Add(website);
        foreach (var secret in SecretsOf(entry)) hash.AddBytes(secret);
        return hash.ToHashCode();
    }

    public static bool IsDigits(ReadOnlySpan<byte> text) => !text.ContainsAnyExceptInRange((byte)'0', (byte)'9');

    private static bool IsText(byte[]? secret, int max) => secret is not null && secret.Length <= max && Utf8.IsValid(secret);

    private static bool IsExpiry(string? text) => text is
        "" or ['0', >= '1' and <= '9', '/', >= '0' and <= '9', >= '0' and <= '9'] or ['1', >= '0' and <= '2', '/', >= '0' and <= '9', >= '0' and <= '9'];
}
