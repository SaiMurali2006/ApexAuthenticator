using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Apex.Design;

// An app's mark: a shield on a rounded square in the accent colour. The apex, its raised top, and the body are the same in the whole family.
// The sign cut out of the body is the app's own. It is a path on a 32 × 32 canvas that only uses M, L, C and Z with absolute numbers.
// The icon is drawn from the same path as the mark on screen, so it is sharp at every size and follows the accent.
public sealed partial class AppMark(string sign)
{
    private const int Samples = 8;
    private const int CurveSteps = 12;
    private const float Canvas = 32;
    private const string Apex = "M16.37,4.49 L25.97,9.49 C26.23,9.63 26.4,9.9 26.4,10.2 L26.4,13 C26.4,13.28 26.25,13.54 26.01,13.68 C25.78,13.83 25.48,13.84 25.23,13.71 L16,8.9 L6.77,13.71 C6.52,13.84 6.22,13.83 5.99,13.68 C5.75,13.54 5.6,13.28 5.6,13 L5.6,10.2 C5.6,9.9 5.77,9.63 6.03,9.49 L15.63,4.49 C15.86,4.37 16.14,4.37 16.37,4.49 Z";
    private const string Body = "M16.36,11.49 L25.96,16.39 C26.25,16.54 26.42,16.84 26.4,17.17 C25.97,22.17 22.04,25.89 16.29,28.14 C16.1,28.22 15.9,28.22 15.71,28.14 C9.96,25.89 6.03,22.17 5.6,17.17 C5.58,16.84 5.75,16.54 6.04,16.39 L15.64,11.49 C15.86,11.37 16.14,11.37 16.36,11.49 Z";

    // In the path syntax shared by XAML and SVG. F0 is the even-odd rule, which cuts the sign out; SVG says it in an attribute instead.
    public string PathData { get; } = $"F0 {Apex} {Body} {sign}";

    // Straight-alpha BGRA, top-down.
    public byte[] Render(int size, Rgba accent)
    {
        var onAccent = AccentPalette.OnColor(accent);
        var margin = Math.Max(1, (int)MathF.Round(size * 0.035f));
        float side = size - 2 * margin, radius = side * 0.27f, center = size / 2f;
        var edges = Flatten(PathData);

        bool InSquare(float x, float y)
        {
            var dx = MathF.Max(MathF.Abs(x - center) - (side / 2 - radius), 0);
            var dy = MathF.Max(MathF.Abs(y - center) - (side / 2 - radius), 0);
            return dx * dx + dy * dy <= radius * radius;
        }

        // Where a row of samples crosses the outline. A point is inside if an odd number of crossings is to its left.
        float[] Crossings(float sampleY)
        {
            var y = (sampleY - margin) * Canvas / side;
            return [.. edges.Where(edge => edge.From.Y > y != edge.To.Y > y)
                .Select(edge => margin + (edge.From.X + (y - edge.From.Y) / (edge.To.Y - edge.From.Y) * (edge.To.X - edge.From.X)) * side / Canvas)];
        }

        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            var rows = Enumerable.Range(0, Samples).Select(row => y + (row + 0.5f) / Samples).Select(sampleY => (Y: sampleY, Crossings: Crossings(sampleY))).ToArray();
            for (var x = 0; x < size; x++)
            {
                int square = 0, shape = 0;
                foreach (var row in rows)
                    for (var column = 0; column < Samples; column++)
                    {
                        var sampleX = x + (column + 0.5f) / Samples;
                        if (!InSquare(sampleX, row.Y)) continue;
                        square++;
                        var inside = false;
                        foreach (var crossing in row.Crossings) inside ^= crossing < sampleX;
                        if (inside) shape++;
                    }
                if (square == 0) continue;
                var offset = (y * size + x) * 4;
                pixels[offset] = Blend(accent.B, onAccent.B);
                pixels[offset + 1] = Blend(accent.G, onAccent.G);
                pixels[offset + 2] = Blend(accent.R, onAccent.R);
                pixels[offset + 3] = (byte)(255 * square / (Samples * Samples));

                byte Blend(byte back, byte front) => (byte)((back * (square - shape) + front * shape + square / 2) / square);
            }
        }
        return pixels;
    }

    // The outline as straight lines.
    private static List<(Vector2 From, Vector2 To)> Flatten(string path)
    {
        var edges = new List<(Vector2 From, Vector2 To)>();
        Vector2 start = default, at = default;
        foreach (Match step in Steps().Matches(path))
        {
            var numbers = step.Groups[2].Value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(number => float.Parse(number, CultureInfo.InvariantCulture)).ToArray();
            var points = numbers.Chunk(2).Select(pair => new Vector2(pair[0], pair[1])).ToArray();
            switch (step.Groups[1].Value)
            {
                case "M": start = at = points[0]; break;
                case "L": LineTo(points[0]); break;
                case "C":
                    var from = at;
                    for (var i = 1; i <= CurveSteps; i++)
                    {
                        float t = (float)i / CurveSteps, rest = 1 - t;
                        LineTo(rest * rest * rest * from + 3 * rest * rest * t * points[0] + 3 * rest * t * t * points[1] + t * t * t * points[2]);
                    }
                    break;
                default: LineTo(start); break;
            }
        }
        return edges;

        void LineTo(Vector2 to)
        {
            edges.Add((at, to));
            at = to;
        }
    }

    [GeneratedRegex("([MLCZ])([^MLCZ]*)")]
    private static partial Regex Steps();
}
