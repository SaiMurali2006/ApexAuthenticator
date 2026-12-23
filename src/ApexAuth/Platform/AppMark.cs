using System.ComponentModel;
using System.Runtime.InteropServices;
using ApexAuth.Services;
using Windows.UI;

namespace ApexAuth.Platform;

// The app mark: an accent rounded square with a bold "A". Drawn from geometry so it is sharp at every size and follows the accent.
internal static unsafe class AppMark
{
    private const int Samples = 8;
    private const uint IconVersion = 0x00030000;

    // The caller owns the returned HICON.
    public static nint CreateIcon(int size, Color accent)
    {
        var image = EncodeImage(size, accent);
        fixed (byte* bits = image)
        {
            var icon = Native.CreateIconFromResourceEx(bits, (uint)image.Length, 1, IconVersion, size, size, 0);
            return icon != 0 ? icon : throw new Win32Exception();
        }
    }

    // Straight-alpha BGRA, top-down.
    public static byte[] Render(int size, Color accent)
    {
        var onAccent = ThemeService.OnColor(accent);
        var margin = Math.Max(1, (int)MathF.Round(size * 0.035f));
        float side = size - 2 * margin, radius = side * 0.27f, center = size / 2f;

        // Horizontal edges sit on whole pixels, otherwise the letter blurs at tray sizes.
        float top = MathF.Round(margin + side * 0.215f), bottom = MathF.Round(margin + side * 0.785f), height = bottom - top;
        float barTop = MathF.Round(top + height * 0.6f), barBottom = barTop + MathF.Max(1, MathF.Round(height * 0.15f));
        float halfTop = side * 0.09f, halfBottom = side * 0.305f, leg = side * 0.148f;

        bool InBody(float x, float y)
        {
            var dx = MathF.Max(MathF.Abs(x - center) - (side / 2 - radius), 0);
            var dy = MathF.Max(MathF.Abs(y - center) - (side / 2 - radius), 0);
            return dx * dx + dy * dy <= radius * radius;
        }

        bool InLetter(float x, float y)
        {
            if (y < top || y >= bottom) return false;
            var half = halfTop + (halfBottom - halfTop) * (y - top) / height;
            var distance = MathF.Abs(x - center);
            return distance <= half && (distance > half - leg || (y >= barTop && y < barBottom));
        }

        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            int body = 0, letter = 0;
            for (var sample = 0; sample < Samples * Samples; sample++)
            {
                var sampleX = x + (sample % Samples + 0.5f) / Samples;
                var sampleY = y + (sample / Samples + 0.5f) / Samples;
                if (!InBody(sampleX, sampleY)) continue;
                body++;
                if (InLetter(sampleX, sampleY)) letter++;
            }
            if (body == 0) continue;
            var offset = (y * size + x) * 4;
            pixels[offset] = Blend(accent.B, onAccent.B);
            pixels[offset + 1] = Blend(accent.G, onAccent.G);
            pixels[offset + 2] = Blend(accent.R, onAccent.R);
            pixels[offset + 3] = (byte)(255 * body / (Samples * Samples));

            byte Blend(byte back, byte front) => (byte)((back * (body - letter) + front * letter + body / 2) / body);
        }
        return pixels;
    }

    // Icon image as stored in .ico files and icon resources: header, bottom-up BGRA, then a 1-bit transparency mask.
    public static byte[] EncodeImage(int size, Color accent)
    {
        var pixels = Render(size, accent);
        var header = new BitmapInfoHeader { Size = (uint)sizeof(BitmapInfoHeader), Width = size, Height = size * 2, Planes = 1, BitCount = 32 };
        int maskStride = (size + 31) / 32 * 4, maskStart = sizeof(BitmapInfoHeader) + pixels.Length;
        var image = new byte[maskStart + maskStride * size];
        MemoryMarshal.Write(image, in header);
        for (var y = 0; y < size; y++)
        {
            var row = size - 1 - y;
            pixels.AsSpan(y * size * 4, size * 4).CopyTo(image.AsSpan(sizeof(BitmapInfoHeader) + row * size * 4));
            for (var x = 0; x < size; x++)
                if (pixels[(y * size + x) * 4 + 3] == 0)
                    image[maskStart + row * maskStride + x / 8] |= (byte)(0x80 >> (x % 8));
        }
        return image;
    }
}
