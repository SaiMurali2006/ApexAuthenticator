using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ApexPass.Core;

// One entry while it is being read. It owns the secrets until Finish, so an error half way leaves nothing behind.
// FormatException means that the entry can't be used.
internal sealed class ImportDraft(EntryKind kind, DateTime nowUtc) : IDisposable
{
    private const int Joiner = 0x200D, NonJoiner = 0x200C;

    private readonly Entry _entry = new() { Kind = kind, CreatedUtc = nowUtc, ChangedUtc = nowUtc, PasswordChangedUtc = default };
    // What an entry has no field for. It goes below the notes.
    private readonly SecretBuffer _details = new(EntryItems.MaxNotes);
    private readonly HashSet<LeftOutKind> _leftOut = [];
    private bool _finished;

    public string Title { get; set; } = "";
    public string Folder { set => _entry.Folder = Line(value); }
    public bool Favourite { set => _entry.Favourite = value; }
    public string User { set => _entry.User = Line(value); }
    public string Holder { set => _entry.Holder = Line(value); }
    public DateTime? Created { set => _entry.CreatedUtc = Known(value) ?? nowUtc; }
    public DateTime? Changed { set => _entry.ChangedUtc = Known(value) ?? nowUtc; }
    // Stays unknown without a date, see Entry.
    public DateTime? PasswordChanged { set => _entry.PasswordChangedUtc = Known(value) ?? default; }

    public IReadOnlySet<LeftOutKind> LeftOut => _leftOut;

    // These take over the array. A file can name the same field twice, so an earlier value is wiped.
    public byte[] Notes { set => _entry.Notes = Replace(_entry.Notes, value); }
    public byte[] Password { set => _entry.Password = Replace(_entry.Password, value); }
    public byte[] CardNumber { set => _entry.CardNumber = Replace(_entry.CardNumber, value); }
    public byte[] SecurityCode { set => _entry.SecurityCode = Replace(_entry.SecurityCode, value); }

    public void AddWebsite(string address)
    {
        address = Line(address);
        if (address.Length == 0 || _entry.Websites.Contains(address)) return;
        if (_entry.Websites.Count == EntryItems.MaxWebsites) throw new FormatException("There are too many addresses.");
        _entry.Websites.Add(address);
    }

    // Takes over the array.
    public void AddOldPassword(byte[] password, DateTime? replaced)
    {
        _entry.OldPasswords.Add(new OldPassword { Password = password, ReplacedUtc = Known(replaced) ?? nowUtc });
        if (_entry.OldPasswords.Count > EntryItems.MaxOldPasswords) throw new FormatException("There are too many old passwords.");
    }

    public void LeaveOut(LeftOutKind kind) => _leftOut.Add(kind);

    // The notes say that there was one, but never what it was.
    public void LeaveOutCode()
    {
        if (_leftOut.Add(LeftOutKind.Code)) AddLines("2-step code not imported"u8);
    }

    // One "Name: value" line.
    public void AddDetail(ReadOnlySpan<byte> name, ReadOnlySpan<byte> value)
    {
        if (name.IsEmpty && value.IsEmpty) return;
        AddLines(name.IsEmpty ? "Custom field"u8 : name);
        _details.Append(value.IsEmpty ? ":"u8 : ": "u8);
        _details.Append(value);
    }

    public void AddLines(ReadOnlySpan<byte> lines)
    {
        if (_details.Length > 0 && !lines.IsEmpty) _details.Append("\n"u8);
        _details.Append(lines);
    }

    public void SetExpiry(string month, string year)
    {
        (month, year) = (Line(month), Line(year));
        if (int.TryParse(month, NumberStyles.None, CultureInfo.InvariantCulture, out var m) && m is >= 1 and <= 12
            && int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var y) && (year.Length == 2 || y is >= 2000 and <= 2099))
        {
            _entry.Expiry = string.Create(CultureInfo.InvariantCulture, $"{m:00}/{y % 100:00}");
        }
        else if (month.Length + year.Length > 0)
        {
            AddDetail("Expires"u8, Encoding.UTF8.GetBytes(month.Length > 0 && year.Length > 0 ? $"{month}/{year}" : month + year));
        }
    }

    public Entry Finish()
    {
        _entry.CardNumber = DigitsOnly(_entry.CardNumber, "Card number"u8, EntryItems.MaxCardDigits);
        _entry.SecurityCode = DigitsOnly(_entry.SecurityCode, "Security code"u8, EntryItems.MaxCodeDigits);
        AddDetailsToNotes();
        _entry.OldPasswords = [.. _entry.OldPasswords.OrderByDescending(old => old.ReplacedUtc)];
        _entry.Title = new[] { Line(Title), _entry.Websites.Select(WebAddress.HostOf).FirstOrDefault(host => host.Length > 0, ""), _entry.User, "Untitled" }.First(IsVisible);

        // The vault refuses a whole import when a single entry breaks a rule.
        try
        {
            new EntryItems().Validate(_entry);
        }
        catch (ArgumentException ex)
        {
            throw new FormatException("The entry breaks a rule of the vault.", ex);
        }
        _finished = true;
        return _entry;
    }

    public void Dispose()
    {
        _details.Dispose();
        if (!_finished) ImportedFile.Wipe(_entry);
    }

    private void AddDetailsToNotes()
    {
        if (_details.Length == 0) return;
        using var notes = new SecretBuffer(EntryItems.MaxNotes);
        notes.Append(_entry.Notes);
        if (notes.Length > 0) notes.Append("\n\n"u8);
        var details = _details.ToArray();
        try
        {
            notes.Append(details);
            Notes = notes.ToArray();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(details);
        }
    }

    // Spaces and dashes between the digits don't matter. Anything else isn't a number and moves to the notes. Wipes `value`.
    private byte[] DigitsOnly(byte[] value, ReadOnlySpan<byte> name, int max)
    {
        try
        {
            var count = 0;
            foreach (var c in value)
                if (char.IsAsciiDigit((char)c)) count++;

            if (count > max || value.AsSpan().ContainsAnyExcept(" -0123456789"u8))
            {
                AddDetail(name, value);
                return [];
            }

            var digits = new byte[count];
            var next = 0;
            foreach (var c in value)
                if (char.IsAsciiDigit((char)c)) digits[next++] = c;
            return digits;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(value);
        }
    }

    // Dates before 1970 or in the future are mistakes.
    private DateTime? Known(DateTime? date) => date > DateTime.UnixEpoch && date <= nowUtc ? date : null;

    internal static byte[] Replace(byte[] old, byte[] next)
    {
        CryptographicOperations.ZeroMemory(old);
        return next;
    }

    // For text that is shown on one line. Format characters can't be seen, and one of them even turns the text around.
    // Only the two joiners stay: some languages and many emoji need them.
    internal static string Line(string text)
    {
        var line = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator) line.Append(' ');
            else if (category != UnicodeCategory.Format || rune.Value is Joiner or NonJoiner) line.Append(rune);
        }
        return line.ToString().Trim();
    }

    // False for spaces, joiners and accents without a letter.
    internal static bool IsVisible(string text) => text.EnumerateRunes().Any(rune => Rune.IsLetterOrDigit(rune) || Rune.IsPunctuation(rune) || Rune.IsSymbol(rune));
}
