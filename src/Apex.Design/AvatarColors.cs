using System.Globalization;

namespace Apex.Design;

// The tile with a letter in front of a list item. The same name always gets the same colour.
public static class AvatarColors
{
    private const int HueCount = 12;

    public static string LetterFor(string name)
    {
        name = name.Trim();
        return name.Length > 0 ? StringInfo.GetNextTextElement(name).ToUpperInvariant() : "?";
    }

    // Even OKLCH lightness gives every hue the same weight and the same contrast.
    public static (Rgba Fill, Rgba Text) For(string name, bool dark)
    {
        var hash = 2166136261u;
        foreach (var c in name.ToUpperInvariant()) hash = (hash ^ c) * 16777619u;
        hash = (hash ^ (hash >> 15)) * 2246822519u;
        var degrees = (hash ^ (hash >> 13)) % HueCount * 360.0 / HueCount + 12;
        return dark
            ? (ColorMath.FromOklch(0.37, 0.08, degrees), ColorMath.FromOklch(0.88, 0.09, degrees))
            : (ColorMath.FromOklch(0.935, 0.042, degrees), ColorMath.FromOklch(0.5, 0.15, degrees));
    }
}
