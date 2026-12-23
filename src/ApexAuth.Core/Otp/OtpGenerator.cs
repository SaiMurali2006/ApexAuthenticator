using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using ApexAuth.Core.Models;

namespace ApexAuth.Core.Otp;

public static class OtpGenerator
{
    internal const int MinDigits = 6;
    internal const int MaxDigits = 8;
    internal const int MinPeriod = 1;
    internal const int MaxPeriod = 300;

    // Current code: TOTP uses `now`, HOTP uses account.Counter. Zero-padded to account.Digits.
    public static string Generate(Account account, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(account.Digits, MinDigits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(account.Digits, MaxDigits);

        var counter = account.Type == OtpType.Hotp
            ? account.Counter
            : (now.ToUnixTimeSeconds() - SecondsIntoPeriod(account, now)) / account.Period;

        Span<byte> message = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(message, counter);

        Span<byte> hash = stackalloc byte[HMACSHA512.HashSizeInBytes];
        try
        {
            var length = account.Algorithm switch
            {
                OtpHash.Sha1 => HMACSHA1.HashData(account.Secret, message, hash),
                OtpHash.Sha256 => HMACSHA256.HashData(account.Secret, message, hash),
                OtpHash.Sha512 => HMACSHA512.HashData(account.Secret, message, hash),
                _ => throw new ArgumentOutOfRangeException(nameof(account), "Unknown hash algorithm."),
            };
            var offset = hash[length - 1] & 0x0f;
            var value = BinaryPrimitives.ReadUInt32BigEndian(hash[offset..]) & 0x7fffffff;
            var modulus = account.Digits switch { 6 => 1_000_000u, 7 => 10_000_000u, _ => 100_000_000u };
            return (value % modulus).ToString(CultureInfo.InvariantCulture).PadLeft(account.Digits, '0');
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    // Splits for display: 6 -> "123 456", 7 -> "123 4567", 8 -> "1234 5678".
    public static string Format(string code) => code.Length is >= MinDigits and <= MaxDigits
        ? string.Concat(code.AsSpan(0, code.Length / 2), " ", code.AsSpan(code.Length / 2))
        : code;

    // Fraction of the period still left, 1.0 down to 0.0.
    public static double RemainingFraction(Account account, DateTimeOffset now)
    {
        var elapsed = SecondsIntoPeriod(account, now) + now.Millisecond / 1000.0;
        return 1.0 - elapsed / account.Period;
    }

    public static int RemainingSeconds(Account account, DateTimeOffset now) =>
        account.Period - SecondsIntoPeriod(account, now);

    private static int SecondsIntoPeriod(Account account, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(account.Period, MinPeriod);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(account.Period, MaxPeriod);
        var remainder = (int)(now.ToUnixTimeSeconds() % account.Period);
        return remainder < 0 ? remainder + account.Period : remainder;
    }
}
