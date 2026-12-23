using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Apex.Platform;

// Turns straight-alpha BGRA pixels into a Windows icon. The app draws its own mark; see DrawIcon in TrayIcon and NativeWindow.
public static unsafe class IconImage
{
    private const uint IconVersion = 0x00030000;

    // The caller owns the returned HICON.
    internal static nint Create(int size, Func<int, byte[]> draw)
    {
        var image = Encode(size, draw(size));
        fixed (byte* bits = image)
        {
            var icon = Native.CreateIconFromResourceEx(bits, (uint)image.Length, 1, IconVersion, size, size, 0);
            return icon != 0 ? icon : throw new Win32Exception();
        }
    }

    // Icon image as stored in .ico files and icon resources: header, bottom-up BGRA, then a 1-bit transparency mask.
    public static byte[] Encode(int size, byte[] pixels)
    {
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
