namespace Apex.Design;

// An app's mark: a rounded square in the accent colour with a shape of the app's own.
// The icon is drawn from geometry, so it is sharp at every size and follows the accent.
public abstract class AppMark
{
    private const int Samples = 8;

    // The shape on a 32 × 32 canvas, in the path syntax shared by XAML and SVG. For the title bar and the lock screen.
    public abstract string PathData { get; }

    // The same shape for an icon: whether a point is inside. The square starts at `margin` on both axes and is `side` wide.
    // Put long horizontal edges on whole pixels, otherwise the shape blurs at tray sizes.
    protected abstract Func<float, float, bool> Shape(float margin, float side);

    // Straight-alpha BGRA, top-down.
    public byte[] Render(int size, Rgba accent)
    {
        var onAccent = AccentPalette.OnColor(accent);
        var margin = Math.Max(1, (int)MathF.Round(size * 0.035f));
        float side = size - 2 * margin, radius = side * 0.27f, center = size / 2f;
        var inShape = Shape(margin, side);

        bool InBody(float x, float y)
        {
            var dx = MathF.Max(MathF.Abs(x - center) - (side / 2 - radius), 0);
            var dy = MathF.Max(MathF.Abs(y - center) - (side / 2 - radius), 0);
            return dx * dx + dy * dy <= radius * radius;
        }

        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            int body = 0, shape = 0;
            for (var sample = 0; sample < Samples * Samples; sample++)
            {
                var sampleX = x + (sample % Samples + 0.5f) / Samples;
                var sampleY = y + (sample / Samples + 0.5f) / Samples;
                if (!InBody(sampleX, sampleY)) continue;
                body++;
                if (inShape(sampleX, sampleY)) shape++;
            }
            if (body == 0) continue;
            var offset = (y * size + x) * 4;
            pixels[offset] = Blend(accent.B, onAccent.B);
            pixels[offset + 1] = Blend(accent.G, onAccent.G);
            pixels[offset + 2] = Blend(accent.R, onAccent.R);
            pixels[offset + 3] = (byte)(255 * body / (Samples * Samples));

            byte Blend(byte back, byte front) => (byte)((back * (body - shape) + front * shape + body / 2) / body);
        }
        return pixels;
    }
}
