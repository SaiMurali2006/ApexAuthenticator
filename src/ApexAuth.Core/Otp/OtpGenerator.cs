using ApexAuth.Core.Models;

namespace ApexAuth.Core.Otp;

public static class OtpGenerator
{
    // Current code: TOTP uses `now`, HOTP uses account.Counter. Zero-padded to account.Digits.
    public static string Generate(Account account, DateTimeOffset now) => throw new NotImplementedException();
    // Splits for display: 6 -> "123 456", 7 -> "123 4567", 8 -> "1234 5678".
    public static string Format(string code) => throw new NotImplementedException();
    // Fraction of the period still left, 1.0 down to 0.0.
    public static double RemainingFraction(Account account, DateTimeOffset now) => throw new NotImplementedException();
    public static int RemainingSeconds(Account account, DateTimeOffset now) => throw new NotImplementedException();
}
