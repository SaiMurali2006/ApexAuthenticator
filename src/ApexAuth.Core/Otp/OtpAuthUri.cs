using ApexAuth.Core.Models;

namespace ApexAuth.Core.Otp;

public static class OtpAuthUri
{
    // Parses otpauth://totp|hotp/... Error is a short, user-facing sentence.
    public static bool TryParse(string text, out Account account, out string error) => throw new NotImplementedException();
    public static string Build(Account account) => throw new NotImplementedException();
}
