using System.Globalization;
using System.Security.Cryptography;
using System.Text;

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
    internal const int KeptPasswords = 5;
    private const int MinCardDigits = 12, MinCodeDigits = 3;

    // Also about a password, user name, folder or notes that are too long.
    public string? TitleError { get; private init; }
    public string? WebsiteError { get; private init; }
    // About the number or the holder.
    public string? CardError { get; private init; }
    public string? SecurityCodeError { get; private init; }
    public string? ExpiryError { get; private init; }
    public Entry? Entry { get; private init; }

    // `existing` is the entry being edited, or null. It is never changed: the result is a copy with the same id.
    // A replaced password moves to OldPasswords. Only the fields of the chosen kind are kept.
    public static EntryForm Read(EntryDraft draft, Entry? existing, DateTime nowUtc)
    {
        var (isLogin, isCard) = (draft.Kind == EntryKind.Login, draft.Kind == EntryKind.Card);
        List<string> websites = isLogin ? ReadWebsites(draft.Websites) : [];
        var title = draft.Title.Trim();
        if (title.Length == 0) title = websites.Select(WebAddress.HostOf).FirstOrDefault(host => host.Length > 0, "");
        var expiry = "";

        // No secret is turned into bytes until everything is fine, so an error leaves nothing to wipe.
        var form = new EntryForm
        {
            TitleError = title.Length == 0 ? "Give it a title." : FindLengthProblem(draft, title),
            WebsiteError = FindWebsiteProblem(websites, existing),
            CardError = isCard ? FindCardProblem(draft, existing) : null,
            SecurityCodeError = isCard && !IsSecurityCode(draft.SecurityCode, existing) ? $"Check the security code. It has {MinCodeDigits} or {EntryItems.MaxCodeDigits} digits." : null,
            ExpiryError = isCard && !TryReadExpiry(draft.Expiry, out expiry) ? "Check the expiry date. Enter it like 04/29." : null
        };
        if (form is not { TitleError: null, WebsiteError: null, CardError: null, SecurityCodeError: null, ExpiryError: null }) return form;

        byte[] password = isLogin ? Encoding.UTF8.GetBytes(draft.Password) : [];
        var samePassword = existing is not null && existing.Password.AsSpan().SequenceEqual(password);
        return new EntryForm
        {
            Entry = new Entry
            {
                Id = existing?.Id ?? Guid.NewGuid(),
                Kind = draft.Kind,
                Title = title,
                Folder = draft.Folder.Trim(),
                Favourite = draft.Favourite,
                Notes = Encoding.UTF8.GetBytes(draft.Notes),
                User = isLogin ? draft.User.Trim() : "",
                Password = password,
                Websites = websites,
                OldPasswords = isLogin && existing is not null ? OldPasswordsOf(existing, samePassword, nowUtc) : [],
                PasswordChangedUtc = samePassword ? existing!.PasswordChangedUtc : nowUtc,
                Holder = isCard ? draft.Holder.Trim() : "",
                CardNumber = isCard ? DigitsIn(draft.CardNumber) : [],
                SecurityCode = isCard ? DigitsIn(draft.SecurityCode) : [],
                Expiry = expiry,
                CreatedUtc = existing?.CreatedUtc ?? nowUtc,
                ChangedUtc = nowUtc
            }
        };
    }

    public static EntryDraft Edit(Entry entry) => new()
    {
        Kind = entry.Kind,
        Title = entry.Title,
        Folder = entry.Folder,
        Favourite = entry.Favourite,
        Notes = Encoding.UTF8.GetString(entry.Notes),
        User = entry.User,
        Password = Encoding.UTF8.GetString(entry.Password),
        Websites = string.Join('\n', entry.Websites),
        Holder = entry.Holder,
        CardNumber = Encoding.UTF8.GetString(entry.CardNumber),
        Expiry = entry.Expiry,
        SecurityCode = Encoding.UTF8.GetString(entry.SecurityCode)
    };

    // Wipes the secrets of Entry. The vault keeps copies of its own, so call this once saving is over.
    public void Clear()
    {
        if (Entry is null) return;
        foreach (var secret in new EntryItems().SecretsOf(Entry)) CryptographicOperations.ZeroMemory(secret);
    }

    private static List<OldPassword> OldPasswordsOf(Entry existing, bool samePassword, DateTime nowUtc)
    {
        IEnumerable<OldPassword> old = existing.OldPasswords;
        if (!samePassword && existing.Password.Length > 0)
            old = old.Prepend(new OldPassword { Password = existing.Password, ReplacedUtc = nowUtc }).Take(KeptPasswords);
        return [.. old.Select(EntryItems.Copy)];
    }

    // The limits of EntryItems.Validate, so that whatever passes here can be saved.
    private static string? FindLengthProblem(EntryDraft draft, string title)
    {
        var isLogin = draft.Kind == EntryKind.Login;
        return title.Length > EntryItems.MaxText ? "That title is too long. Shorten it."
            : draft.Folder.Trim().Length > EntryItems.MaxText ? "The folder name is too long. Shorten it."
            : isLogin && draft.User.Trim().Length > EntryItems.MaxText ? "The user name is too long. Shorten it."
            : isLogin && Encoding.UTF8.GetByteCount(draft.Password) > EntryItems.MaxPassword ? "The password is too long. Check that you pasted the right text."
            : Encoding.UTF8.GetByteCount(draft.Notes) > EntryItems.MaxNotes ? "The notes are too long. Move some of them to another note."
            : null;
    }

    private static List<string> ReadWebsites(string text) =>
        [.. text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).DistinctBy(IgnoringHostCase)];

    // Short links can differ in upper and lower case only, and lead to different places. That doesn't go for the host in front of the path.
    private static string IgnoringHostCase(string website)
    {
        var scheme = website.IndexOf("//", StringComparison.Ordinal);
        var host = scheme < 0 ? 0 : scheme + 2;
        var length = website.AsSpan(host).IndexOfAny("/?#");
        var path = length < 0 ? website.Length : host + length;
        return website[..path].ToLowerInvariant() + website[path..];
    }

    // An import may bring a website, card number or security code that would be refused here. Left as it is, it must not stop someone from editing the rest.
    private static string? FindWebsiteProblem(List<string> websites, Entry? existing) =>
        websites.Count > EntryItems.MaxWebsites ? $"That's too many websites. Keep at most {EntryItems.MaxWebsites}."
        : websites.Any(website => website.Length > EntryItems.MaxWebsite) ? "One of the websites is too long. Shorten it."
        : websites.Any(website => !WebAddress.IsValid(website) && existing?.Websites.Contains(website) != true) ? "Check the websites. Each line needs one address, such as example.com."
        : null;

    private static string? FindCardProblem(EntryDraft draft, Entry? existing)
    {
        var digits = draft.CardNumber.Count(char.IsAsciiDigit);
        var sameNumber = HasSameDigits(draft.CardNumber, existing?.CardNumber);
        return !HasOnlyDigits(draft.CardNumber) || (!sameNumber && digits is not 0 and (< MinCardDigits or > EntryItems.MaxCardDigits))
                ? $"Check the card number. It has {MinCardDigits} to {EntryItems.MaxCardDigits} digits."
            : !sameNumber && !PassesLuhn(draft.CardNumber) ? "Check the card number. One of the digits isn't right."
            : draft.Holder.Trim().Length > EntryItems.MaxText ? "The name on the card is too long. Shorten it."
            : null;
    }

    private static bool IsSecurityCode(string text, Entry? existing) =>
        HasOnlyDigits(text) && (text.Count(char.IsAsciiDigit) is 0 or (>= MinCodeDigits and <= EntryItems.MaxCodeDigits) || HasSameDigits(text, existing?.SecurityCode));

    private static bool HasSameDigits(string text, byte[]? stored) =>
        stored is not null && text.Where(char.IsAsciiDigit).SequenceEqual(stored.Select(digit => (char)digit));

    // Spaces and dashes don't count.
    private static bool HasOnlyDigits(string text) =>
        text.All(character => char.IsAsciiDigit(character) || char.IsWhiteSpace(character) || char.GetUnicodeCategory(character) == UnicodeCategory.DashPunctuation);

    // The last digit of a card number is a checksum of the others.
    private static bool PassesLuhn(string number)
    {
        var (sum, twice) = (0, false);
        foreach (var character in number.Where(char.IsAsciiDigit).Reverse())
        {
            var digit = (character - '0') * (twice ? 2 : 1);
            sum += digit > 9 ? digit - 9 : digit;
            twice = !twice;
        }
        return sum % 10 == 0;
    }

    private static byte[] DigitsIn(string text)
    {
        var digits = new byte[text.Count(char.IsAsciiDigit)];
        var next = 0;
        foreach (var character in text.Where(char.IsAsciiDigit)) digits[next++] = (byte)character;
        return digits;
    }

    // Takes 1/27, 01/27 and 01/2027.
    private static bool TryReadExpiry(string text, out string expiry)
    {
        expiry = "";
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (text.Split('/', StringSplitOptions.TrimEntries) is not [{ Length: 1 or 2 } month, { Length: 2 or 4 } year]
            || !int.TryParse(month, NumberStyles.None, CultureInfo.InvariantCulture, out var monthNumber) || monthNumber is < 1 or > 12
            || !int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var yearNumber) || (year.Length == 4 && yearNumber / 100 != 20))
        {
            return false;
        }

        expiry = string.Create(CultureInfo.InvariantCulture, $"{monthNumber:00}/{yearNumber % 100:00}");
        return true;
    }
}
