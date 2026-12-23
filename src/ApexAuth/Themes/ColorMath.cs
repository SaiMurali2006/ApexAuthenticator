using Windows.UI;

namespace ApexAuth.Themes;

// WCAG contrast plus OKLCH adjustments, so an accent can change lightness without drifting in hue.
internal static class ColorMath
{
    public static Color FromOklch(double lightness, double chroma, double hueDegrees)
    {
        lightness = Math.Clamp(lightness, 0, 1);
        if (TryConvert(lightness, chroma, hueDegrees, out var exact)) return exact;

        double low = 0, high = chroma;
        for (var i = 0; i < 16; i++)
        {
            var mid = (low + high) / 2;
            if (TryConvert(lightness, mid, hueDegrees, out _)) low = mid; else high = mid;
        }
        TryConvert(lightness, low, hueDegrees, out var clipped);
        return clipped;
    }

    public static (double L, double C, double H) ToOklch(Color color)
    {
        double r = Linear(color.R), g = Linear(color.G), b = Linear(color.B);
        var l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        var m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        var s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        var lightness = 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s;
        var a = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s;
        var bb = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
        return (lightness, Math.Sqrt(a * a + bb * bb), Math.Atan2(bb, a) * 180 / Math.PI);
    }

    public static double Contrast(Color a, Color b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    // Straight-alpha source-over; `below` must be opaque.
    public static Color Over(Color above, Color below)
    {
        var alpha = above.A / 255.0;
        return Color.FromArgb(255,
            (byte)Math.Round(above.R * alpha + below.R * (1 - alpha)),
            (byte)Math.Round(above.G * alpha + below.G * (1 - alpha)),
            (byte)Math.Round(above.B * alpha + below.B * (1 - alpha)));
    }

    public static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    // The nearest lightness, moving only lighter or only darker, that reaches `minimum` against every surface.
    public static Color ReachContrast(Color color, double minimum, bool lighten, params Color[] surfaces)
    {
        if (Passes(color)) return color;
        var (lightness, chroma, hue) = ToOklch(color);
        double near = lightness, far = lighten ? 1 : 0;
        for (var i = 0; i < 20; i++)
        {
            var mid = (near + far) / 2;
            if (Passes(FromOklch(mid, chroma, hue))) far = mid; else near = mid;
        }
        return FromOklch(far, chroma, hue);

        bool Passes(Color candidate) => surfaces.All(surface => Contrast(candidate, surface) >= minimum);
    }

    public static Color ShiftLightness(Color color, double amount)
    {
        var (lightness, chroma, hue) = ToOklch(color);
        return FromOklch(lightness + amount, chroma, hue);
    }

    private static double Luminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private static bool TryConvert(double lightness, double chroma, double hueDegrees, out Color color)
    {
        var hue = hueDegrees * Math.PI / 180;
        double a = chroma * Math.Cos(hue), b = chroma * Math.Sin(hue);
        var l = Math.Pow(lightness + 0.3963377774 * a + 0.2158037573 * b, 3);
        var m = Math.Pow(lightness - 0.1055613458 * a - 0.0638541728 * b, 3);
        var s = Math.Pow(lightness - 0.0894841775 * a - 1.2914855480 * b, 3);
        var red = 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s;
        var green = -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s;
        var blue = -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s;
        color = Color.FromArgb(255, Channel(red), Channel(green), Channel(blue));
        const double slack = 0.0005;
        return red > -slack && red < 1 + slack && green > -slack && green < 1 + slack && blue > -slack && blue < 1 + slack;
    }

    private static byte Channel(double linear)
    {
        linear = Math.Clamp(linear, 0, 1);
        var value = linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        return (byte)Math.Round(value * 255);
    }
}
