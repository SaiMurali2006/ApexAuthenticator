namespace ApexAuth.Core.Qr;

internal sealed record GrayImage(byte[] Pixels, int Width, int Height)
{
    public static GrayImage FromBgra(PixelImage image)
    {
        var (source, width) = (image.Bgra, image.Width);
        var pixels = new byte[width * image.Height];
        Parallel.For(0, image.Height, y =>
        {
            var from = source.AsSpan((int)((long)y * width * 4), width * 4);
            var to = pixels.AsSpan(y * width, width);
            for (var x = 0; x < to.Length; x++)
                to[x] = (byte)((from[4 * x] * 29 + from[4 * x + 1] * 150 + from[4 * x + 2] * 77 + 128) >> 8);
        });
        return new GrayImage(pixels, width, image.Height);
    }

    public GrayImage Invert()
    {
        var pixels = new byte[Pixels.Length];
        for (var i = 0; i < pixels.Length; i++) pixels[i] = (byte)(255 - Pixels[i]);
        return this with { Pixels = pixels };
    }

    // Twice the size, bilinear.
    public GrayImage Double()
    {
        var (source, width, height) = (Pixels, Width, Height);
        var pixels = new byte[width * 2 * height * 2];
        Parallel.For(0, height * 2, y =>
        {
            var top = source.AsSpan(Math.Max((y - 1) >> 1, 0) * width, width);
            var bottom = source.AsSpan(Math.Min((y + 1) >> 1, height - 1) * width, width);
            var bottomWeight = (y & 1) == 0 ? 3 : 1;
            var to = pixels.AsSpan(y * width * 2, width * 2);
            var left = top[0] * (4 - bottomWeight) + bottom[0] * bottomWeight;
            for (var x = 0; x < width; x++)
            {
                var here = top[x] * (4 - bottomWeight) + bottom[x] * bottomWeight;
                var right = x + 1 < width ? top[x + 1] * (4 - bottomWeight) + bottom[x + 1] * bottomWeight : here;
                to[2 * x] = (byte)((left + 3 * here + 8) >> 4);
                to[2 * x + 1] = (byte)((3 * here + right + 8) >> 4);
                left = here;
            }
        });
        return new GrayImage(pixels, width * 2, height * 2);
    }

    // Bilinear sample; pixel (x, y) covers [x, x + 1) and its centre is at x + 0.5.
    public float At(float x, float y)
    {
        x = Math.Clamp(x - 0.5f, 0, Width - 1);
        y = Math.Clamp(y - 0.5f, 0, Height - 1);
        var (x0, y0) = ((int)x, (int)y);
        var (x1, y1) = (Math.Min(x0 + 1, Width - 1), Math.Min(y0 + 1, Height - 1));
        var (fx, fy) = (x - x0, y - y0);
        var top = Pixels[y0 * Width + x0] * (1 - fx) + Pixels[y0 * Width + x1] * fx;
        var bottom = Pixels[y1 * Width + x0] * (1 - fx) + Pixels[y1 * Width + x1] * fx;
        return top * (1 - fy) + bottom * fy;
    }
}
