using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ApexPass.Core;

// One entry while it is being read. It owns the secrets until Finish, so an error half way leaves nothing behind.
// FormatException means that the entry can't be used.
internal sealed class ImportDraft(EntryKind kind, DateTime nowUtc) : IDisposable
{
    private readonly Entry _entry = new() { Kind = kind, CreatedUtc = nowUtc, ChangedUtc = nowUtc, PasswordChangedUtc = nowUtc };
    // What an entry has no field for. It goes below the notes.
    private readonly SecretBuffer _details = new(ImportLimits.MaxNotesSize);
    private bool _finished;

    public string Title { get; set; } = "";
    public string Folder { set => _entry.Folder = Line(value); }
    public bool Favourite { set => _entry.Favourite = value; }
    public string User { set => _entry.User = Line(value); }
    public string Holder { set => _entry.Holder = Line(value); }
    public DateTime? Created { set => _entry.CreatedUtc = Known(value); }
    public DateTime? Changed { set => _entry.ChangedUtc = Known(value); }
    public DateTime? PasswordChanged { set => _entry.PasswordChangedUtc = Known(value); }

    // These take over the array. A file can name the same field twice, so an earlier value is wiped.
    public byte[] Notes { set => _entry.Notes = Replace(_entry.Notes, value); }
    public byte[] Password { set => _entry.Password = Replace(_entry.Password, value); }
    public byte[] CardNumber { set => _entry.CardNumber = Replace(_entry.CardNumber, value); }
    public byte[] SecurityCode { set => _entry.SecurityCode = Replace(_entry.SecurityCode, value); }

    public void AddWebsite(string address)
    {
        address = Line(address);
        if (address.Length == 0 || _entry.Websites.Contains(address)) return;
        if (_entry.Websites.Count == ImportLimits.MaxWebsites) throw new FormatException("There are too many addresses.");
        _entry.Websites.Add(address);
    }

    // Takes over the array.
    public void AddOldPassword(byte[] password, DateTime? replaced)
    {
        _entry.OldPasswords.Add(new OldPassword { Password = password, ReplacedUtc = Known(replaced) });
        if (_entry.OldPasswords.Count > ImportLimits.MaxOldPasswords) throw new FormatException("There are too many old passwords.");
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
        _entry.CardNumber = DigitsOnly(_entry.CardNumber, "Card number"u8, ImportLimits.MaxCardDigits);
        _entry.SecurityCode = DigitsOnly(_entry.SecurityCode, "Security code"u8, ImportLimits.MaxSecurityCodeDigits);
        AddDetailsToNotes();
        _entry.OldPasswords = [.. _entry.OldPasswords.OrderByDescending(old => old.ReplacedUtc)];
        _entry.Title = new[] { Line(Title), _entry.Websites.Select(HostOf).FirstOrDefault(host => host.Length > 0, ""), _entry.User, "Untitled" }.First(text => text.Length > 0);

        if (new[] { _entry.Title, _entry.Folder, _entry.User, _entry.Holder }.Any(text => text.Length > ImportLimits.MaxNameLength)
            || _entry.Websites.Any(address => address.Length > ImportLimits.MaxWebsiteLength)
            || _entry.OldPasswords.Select(old => old.Password).Append(_entry.Password).Any(password => password.Length > ImportLimits.MaxPasswordSize)
            || _entry.Notes.Length > ImportLimits.MaxNotesSize)
        {
            throw new FormatException("A field is too long.");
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
        using var notes = new SecretBuffer(ImportLimits.MaxNotesSize);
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
    private DateTime Known(DateTime? date) => date > DateTime.UnixEpoch && date <= nowUtc ? date.Value : nowUtc;

    internal static byte[] Replace(byte[] old, byte[] next)
    {
        CryptographicOperations.ZeroMemory(old);
        return next;
    }

    // For text that is shown on one line.
    private static string Line(string text) => (text.Any(char.IsControl) ? string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c)) : text).Trim();

    private static string HostOf(string address)
    {
        if (!Uri.TryCreate(address.Contains("://") ? address : "https://" + address, UriKind.Absolute, out var uri)) return "";
        return uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
    }
}
