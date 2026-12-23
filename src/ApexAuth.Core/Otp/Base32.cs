namespace ApexAuth.Core.Otp;

public static class Base32
{
    // Ignores spaces, dashes, case and trailing '='. Rejects every other invalid character and empty input.
    public static bool TryDecode(string text, out byte[] bytes) => throw new NotImplementedException();
    public static string Encode(ReadOnlySpan<byte> bytes) => throw new NotImplementedException();
}
