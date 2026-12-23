using System.Security.Cryptography;

namespace ApexAuth.Core.Otp;

public static class Base32
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    // Ignores whitespace, dashes, case and trailing '='. Rejects every other invalid character and empty input.
    public static bool TryDecode(string text, out byte[] bytes)
    {
        bytes = [];
        if (text is null) return false;

        var end = text.Length;
        while (end > 0 && (text[end - 1] == '=' || IsSeparator(text[end - 1]))) end--;
        var body = text.AsSpan(0, end);

        var symbols = 0;
        foreach (var c in body)
        {
            if (IsSeparator(c)) continue;
            if (ValueOf(c) < 0) return false;
            symbols++;
        }

        // These remainders leave a whole symbol that carries no byte, so the text was cut short or mistyped.
        if (symbols == 0 || symbols % 8 is 1 or 3 or 6) return false;

        var output = new byte[(int)(symbols * 5L / 8)];
        var buffer = 0;
        var bits = 0;
        var written = 0;
        foreach (var c in body)
        {
            if (IsSeparator(c)) continue;
            buffer = ((buffer << 5) | ValueOf(c)) & 0xfff;
            bits += 5;
            if (bits < 8) continue;
            bits -= 8;
            output[written++] = (byte)(buffer >> bits);
        }

        bytes = output;
        return true;
    }

    // Upper case without '=' padding, as otpauth URIs require.
    public static string Encode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return "";

        var output = new char[(int)((bytes.Length * 8L + 4) / 5)];
        var buffer = 0;
        var bits = 0;
        var written = 0;
        foreach (var value in bytes)
        {
            buffer = ((buffer << 8) | value) & 0xfff;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                output[written++] = Alphabet[(buffer >> bits) & 31];
            }
        }
        if (bits > 0) output[written] = Alphabet[(buffer << (5 - bits)) & 31];

        var text = new string(output);
        CryptographicOperations.ZeroMemory(System.Runtime.InteropServices.MemoryMarshal.AsBytes(output.AsSpan()));
        return text;
    }

    private static bool IsSeparator(char c) => c == '-' || char.IsWhiteSpace(c);

    private static int ValueOf(char c) => c switch
    {
        >= 'A' and <= 'Z' => c - 'A',
        >= 'a' and <= 'z' => c - 'a',
        >= '2' and <= '7' => c - '2' + 26,
        _ => -1,
    };
}
