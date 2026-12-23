using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ApexAuth.Core.Qr;
using Microsoft.UI.Windowing;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace ApexAuth.Platform;

public static class ScreenGrabber
{
    private const long MaxPixels = 50_000_000;
    private const uint SourceCopy = 0x00CC0020;
    private const uint BitmapHandle = 2, Dib = 8, DibV5 = 17;
    private const int FileHeaderSize = 14, DibV5HeaderSize = 124;

    // One image per monitor at native resolution.
    public static IReadOnlyList<PixelImage> CaptureMonitors()
    {
        var images = new List<PixelImage>();
        var screen = Native.GetDC(0);
        if (screen == 0) return images;
        try
        {
            // Indexed because enumerating this list throws InvalidCastException.
            var monitors = DisplayArea.FindAll();
            for (var i = 0; i < monitors.Count; i++)
                if (Capture(screen, monitors[i].OuterBounds) is { } image) images.Add(image);
        }
        finally { Native.ReleaseDC(0, screen); }
        return images;
    }

    // Null when the file is unreadable, not an image, or unreasonably large. Transparent areas become white.
    public static async Task<PixelImage?> LoadFileAsync(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            return await DecodeAsync(file.AsRandomAccessStream());
        }
        catch (Exception) { return null; }
    }

    // Bitmap on the clipboard, or null. Transparent areas become white.
    // Call on the UI thread: clipboard objects belong to the thread that got them.
    public static async Task<PixelImage?> FromClipboardAsync()
    {
        try
        {
            if (ReadImageWithAlpha() is { } original)
                return await DecodeAsync(new MemoryStream(original).AsRandomAccessStream());
        }
        // Damaged or unusual data; Windows may still offer a plain bitmap.
        catch (Exception) { }
        try
        {
            var content = Clipboard.GetContent();
            if (!content.Contains(StandardDataFormats.Bitmap)) return null;
            using var stream = await (await content.GetBitmapAsync()).OpenReadAsync();
            return await DecodeAsync(stream);
        }
        catch (Exception) { return null; }
    }

    // The clipboard's standard bitmap has no alpha channel, which turns black on transparent into solid black.
    // PNG and version 5 bitmaps keep it. Returned as the bytes of an image file.
    private static unsafe byte[]? ReadImageWithAlpha()
    {
        if (!SecureClipboard.TryOpen(0)) return null;
        try
        {
            if (ReadClipboard(Native.RegisterClipboardFormatW("PNG")) is { } png) return png;
            // Windows also makes a version 5 bitmap out of the other kinds, listed after its source. Only an original has real alpha.
            var format = 0u;
            do format = Native.EnumClipboardFormats(format); while (format is not (0 or BitmapHandle or Dib or DibV5));
            if (format != DibV5 || ReadClipboard(DibV5) is not { } dib || dib.Length < DibV5HeaderSize) return null;
            var header = MemoryMarshal.Read<BitmapInfoHeader>(dib);
            if (header.Size != DibV5HeaderSize || header.BitCount != 32) return null;

            var file = new byte[FileHeaderSize + dib.Length];
            "BM"u8.CopyTo(file);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), FileHeaderSize + DibV5HeaderSize);
            dib.CopyTo(file, FileHeaderSize);
            return file;
        }
        finally { Native.CloseClipboard(); }
    }

    private static unsafe byte[]? ReadClipboard(uint format)
    {
        var memory = Native.GetClipboardData(format);
        if (memory == 0) return null;
        var source = Native.GlobalLock(memory);
        if (source == null) return null;
        try { return new Span<byte>(source, checked((int)Native.GlobalSize(memory))).ToArray(); }
        finally { Native.GlobalUnlock(memory); }
    }

    private static unsafe PixelImage? Capture(nint screen, RectInt32 bounds)
    {
        var info = new BitmapInfoHeader { Size = (uint)sizeof(BitmapInfoHeader), Width = bounds.Width, Height = -bounds.Height, Planes = 1, BitCount = 32 };
        var memory = Native.CreateCompatibleDC(screen);
        if (memory == 0) return null;
        void* bits;
        var bitmap = Native.CreateDIBSection(memory, &info, 0, &bits, 0, 0);
        try
        {
            if (bitmap == 0) return null;
            var previous = Native.SelectObject(memory, bitmap);
            var copied = Native.BitBlt(memory, 0, 0, bounds.Width, bounds.Height, screen, bounds.X, bounds.Y, SourceCopy) != 0;
            Native.GdiFlush();
            Native.SelectObject(memory, previous);
            if (!copied) return null;
            var source = new Span<byte>(bits, bounds.Width * bounds.Height * 4);
            var pixels = source.ToArray();
            // The screen can show secrets, so the unmanaged copy does not outlive the call.
            source.Clear();
            FlattenOnWhite(pixels, opaque: true);
            return new PixelImage(pixels, bounds.Width, bounds.Height);
        }
        finally
        {
            if (bitmap != 0) Native.DeleteObject(bitmap);
            Native.DeleteDC(memory);
        }
    }

    private static async Task<PixelImage?> DecodeAsync(IRandomAccessStream stream)
    {
        var decoder = await BitmapDecoder.CreateAsync(stream);
        if ((long)decoder.PixelWidth * decoder.PixelHeight > MaxPixels) return null;
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, new BitmapTransform(),
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        var pixels = data.DetachPixelData();
        // Clipboard bitmaps often leave the unused alpha byte at zero.
        FlattenOnWhite(pixels, opaque: IsFullyTransparent(pixels));
        return new PixelImage(pixels, (int)decoder.OrientedPixelWidth, (int)decoder.OrientedPixelHeight);
    }

    private static bool IsFullyTransparent(byte[] bgra)
    {
        foreach (var pixel in MemoryMarshal.Cast<byte, uint>(bgra))
            if (pixel >> 24 != 0) return false;
        return true;
    }

    // QR codes are often black on transparent, which would decode as black on black.
    private static void FlattenOnWhite(byte[] bgra, bool opaque)
    {
        foreach (ref var pixel in MemoryMarshal.Cast<byte, uint>(bgra.AsSpan()))
        {
            var alpha = opaque ? 255 : pixel >> 24;
            if (alpha != 255)
            {
                var white = 255 * (255 - alpha);
                uint blue = ((pixel & 0xFF) * alpha + white) / 255, green = ((pixel >> 8 & 0xFF) * alpha + white) / 255, red = ((pixel >> 16 & 0xFF) * alpha + white) / 255;
                pixel = blue | green << 8 | red << 16;
            }
            pixel |= 0xFF000000;
        }
    }
}
