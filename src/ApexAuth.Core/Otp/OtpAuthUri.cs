using System.Globalization;
using ApexAuth.Core.Models;

namespace ApexAuth.Core.Otp;

// Google's Key URI format: otpauth://TYPE/ISSUER:ACCOUNT?secret=...&issuer=...
public static class OtpAuthUri
{
    private const string Scheme = "otpauth://";
    private const int MaxTextLength = 8192;

    // Parses otpauth://totp|hotp/... Error is a short, user-facing sentence.
    public static bool TryParse(string text, out Account account, out string error)
    {
        account = new Account();
        error = Read(text, account);
        if (error.Length == 0) return true;
        account = new Account();
        return false;
    }

    public static string Build(Account account)
    {
        var name = account.Name.Length > 0 ? account.Name : account.Issuer;
        var hasIssuer = account.Issuer.Length > 0;
        var label = hasIssuer && account.Name.Length > 0
            ? $"{Uri.EscapeDataString(account.Issuer)}:{Uri.EscapeDataString(name)}"
            : Uri.EscapeDataString(name);
        var issuer = hasIssuer ? $"&issuer={Uri.EscapeDataString(account.Issuer)}" : "";
        var type = account.Type == OtpType.Hotp ? "hotp" : "totp";
        var moving = account.Type == OtpType.Hotp
            ? string.Create(CultureInfo.InvariantCulture, $"counter={account.Counter}")
            : string.Create(CultureInfo.InvariantCulture, $"period={account.Period}");
        var algorithm = account.Algorithm switch
        {
            OtpHash.Sha256 => "SHA256",
            OtpHash.Sha512 => "SHA512",
            _ => "SHA1",
        };
        return string.Create(CultureInfo.InvariantCulture,
            $"{Scheme}{type}/{label}?secret={Base32.Encode(account.Secret)}{issuer}&algorithm={algorithm}&digits={account.Digits}&{moving}");
    }

    // Returns an error sentence, or "" on success.
    private static string Read(string text, Account account)
    {
        var rest = text.AsSpan().Trim();
        if (rest.Length > MaxTextLength || !rest.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase))
            return "This isn't a setup code for an authenticator app.";
        rest = rest[Scheme.Length..];

        var question = rest.IndexOf('?');
        var path = question < 0 ? rest : rest[..question];
        var query = question < 0 ? [] : rest[(question + 1)..];
        var slash = path.IndexOf('/');
        var type = slash < 0 ? path : path[..slash];
        var label = slash < 0 ? "" : Uri.UnescapeDataString(path[(slash + 1)..].ToString());

        if (type.Equals("totp", StringComparison.OrdinalIgnoreCase)) account.Type = OtpType.Totp;
        else if (type.Equals("hotp", StringComparison.OrdinalIgnoreCase)) account.Type = OtpType.Hotp;
        else return "ApexAuth doesn't support this type of code.";

        ReadNames(label, UriQuery.Find(query, "issuer") ?? "", account);

        if (UriQuery.Find(query, "algorithm") is { } algorithm)
        {
            switch (algorithm.Trim().Replace("-", "").ToUpperInvariant())
            {
                case "SHA1": account.Algorithm = OtpHash.Sha1; break;
                case "SHA256": account.Algorithm = OtpHash.Sha256; break;
                case "SHA512": account.Algorithm = OtpHash.Sha512; break;
                default: return "ApexAuth doesn't support the algorithm this account uses.";
            }
        }

        if (UriQuery.Find(query, "digits") is { } digitsText)
        {
            if (!TryReadNumber(digitsText, out var digits) || digits is < OtpGenerator.MinDigits or > OtpGenerator.MaxDigits)
                return "ApexAuth only supports codes with 6 to 8 digits.";
            account.Digits = (int)digits;
        }

        if (account.Type == OtpType.Totp && UriQuery.Find(query, "period") is { } periodText)
        {
            if (!TryReadNumber(periodText, out var period) || period is < OtpGenerator.MinPeriod or > OtpGenerator.MaxPeriod)
                return "ApexAuth only supports codes that change every 1 to 300 seconds.";
            account.Period = (int)period;
        }

        // The format requires a counter, but a code without one can only mean a fresh account.
        if (account.Type == OtpType.Hotp && UriQuery.Find(query, "counter") is { } counterText)
        {
            if (!TryReadNumber(counterText, out var counter)) return "The counter in this setup code isn't valid.";
            account.Counter = counter;
        }

        if (UriQuery.Find(query, "secret") is not { } secretText)
            return "This setup code has no secret key. Get a new one from the website.";
        if (!Base32.TryDecode(secretText, out var secret))
            return "The secret key in this setup code isn't valid. Get a new one from the website.";
        account.Secret = secret;
        return "";
    }

    private static void ReadNames(string label, string issuer, Account account)
    {
        // A prefix that differs from the issuer parameter is still an issuer, but the parameter wins.
        if (!AccountText.TryRemoveIssuer(ref label, issuer) && label.IndexOf(':') is >= 0 and var colon)
        {
            if (issuer.Length == 0) issuer = label[..colon];
            label = label[(colon + 1)..];
        }
        account.Issuer = AccountText.Clean(issuer);
        account.Name = AccountText.Clean(label);
    }

    private static bool TryReadNumber(string text, out long value) =>
        long.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
