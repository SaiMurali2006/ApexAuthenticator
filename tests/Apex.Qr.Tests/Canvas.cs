using Apex.Qr;

namespace Apex.Qr.Tests;

internal sealed record Picture(byte[] Bgra, int Width, int Height);

// A small software renderer for test images.
internal sealed class Canvas
{
    private readonly byte[] _pixels;

    public Canvas(int width, int height, byte background = 255)
    {
        (Width, Height) = (width, height);
        _pixels = new byte[width * height * 4];
        Array.Fill(_pixels, background);
    }

    public int Width { get; }
    public int Height { get; }

    public Picture ToImage() => new(_pixels, Width, Height);

    public static float SizeOf(bool[,] modules, float scale) => (modules.GetLength(0) + 8) * scale;

    // Draws with a four-module quiet zone. Edges are smoothed, as a browser does at fractional scales.
    public Canvas DrawCode(bool[,] modules, float left, float top, float scale, bool inverted = false)
    {
        const int Samples = 4;
        var size = modules.GetLength(0);
        var extent = SizeOf(modules, scale);
        for (var y = (int)top; y < Math.Min(Height, MathF.Ceiling(top + extent)); y++)
        for (var x = (int)left; x < Math.Min(Width, MathF.Ceiling(left + extent)); x++)
        {
            var dark = 0;
            for (var sy = 0; sy < Samples; sy++)
            for (var sx = 0; sx < Samples; sx++)
            {
                var column = (int)MathF.Floor((x + (sx + 0.5f) / Samples - left) / scale) - 4;
                var row = (int)MathF.Floor((y + (sy + 0.5f) / Samples - top) / scale) - 4;
                if (row >= 0 && column >= 0 && row < size && column < size && modules[row, column]) dark++;
            }
            var shade = (byte)(255 * dark / (Samples * Samples));
            Set(x, y, inverted ? shade : (byte)(255 - shade));
        }
        return this;
    }

    // Short strokes in rows, roughly as dense as a page of text.
    public Canvas DrawClutter(int seed, bool dark = false)
    {
        var random = new Random(seed);
        for (var line = 0; line + 14 < Height; line += 18)
        for (var x = 4; x + 10 < Width; x += random.Next(6, 12))
        {
            if (random.Next(6) == 0) continue;
            var shade = (byte)random.Next(0, 90);
            for (var stroke = random.Next(2, 5); stroke > 0; stroke--)
                Fill(x + random.Next(6), line + random.Next(8), random.Next(1, 7), random.Next(1, 7), dark ? (byte)(255 - shade) : shade);
        }
        return this;
    }

    public void Fill(int left, int top, int width, int height, byte shade)
    {
        for (var y = top; y < Math.Min(Height, top + height); y++)
        for (var x = left; x < Math.Min(Width, left + width); x++)
            Set(x, y, shade);
    }

    private void Set(int x, int y, byte shade) => _pixels.AsSpan((y * Width + x) * 4, 3).Fill(shade);
}
