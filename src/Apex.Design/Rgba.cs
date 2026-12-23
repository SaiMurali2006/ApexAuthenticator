using System.Globalization;

namespace Apex.Design;

// A colour without any UI framework. Straight alpha.
public readonly record struct Rgba(byte R, byte G, byte B, byte A)
{
    public static Rgba Opaque(byte r, byte g, byte b) => new(r, g, b, 255);

    // "#RRGGBB", with or without the "#".
    public static bool TryParseHex(string hex, out Rgba color)
    {
        color = default;
        var digits = hex.AsSpan().Trim();
        if (digits.StartsWith("#")) digits = digits[1..];
        if (digits.Length != 6 || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, null, out var rgb)) return false;
        color = Opaque((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";
}
