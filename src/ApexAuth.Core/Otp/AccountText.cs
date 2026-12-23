using System.Globalization;
using System.Text;

namespace ApexAuth.Core.Otp;

// Cleans issuer and account names that arrive from QR codes and links.
internal static class AccountText
{
    public const int MaxLength = 128;

    public static string Clean(string text)
    {
        var result = new StringBuilder(Math.Min(text.Length, MaxLength));
        foreach (var rune in text.AsSpan().Trim().EnumerateRunes())
        {
            if (IsUnsafe(rune)) continue;
            if (result.Length + rune.Utf16SequenceLength > MaxLength) break;
            result.Append(rune.ToString());
        }
        return result.ToString().Trim();
    }

    // Turns "GitHub: me" into " me" when the issuer is "GitHub".
    public static bool TryRemoveIssuer(ref string name, string issuer)
    {
        issuer = issuer.Trim();
        var rest = name.AsSpan().TrimStart();
        if (issuer.Length == 0 || !rest.StartsWith(issuer, StringComparison.OrdinalIgnoreCase)) return false;
        rest = rest[issuer.Length..].TrimStart();
        if (rest.IsEmpty || rest[0] != ':') return false;
        name = rest[1..].ToString();
        return true;
    }

    // Bidirectional overrides can make one issuer display as another, and zero-width marks make two look the same.
    private static bool IsUnsafe(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
        || rune.Value is 0x200B or 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069);
}
