using ApexAuth.Core.Qr;

namespace ApexAuth.Platform;

public static class ScreenGrabber
{
    // One image per monitor at native resolution.
    public static IReadOnlyList<PixelImage> CaptureMonitors() => throw new NotImplementedException();
    public static Task<PixelImage?> LoadFileAsync(string path) => throw new NotImplementedException();
    // Bitmap on the clipboard, or null.
    public static Task<PixelImage?> FromClipboardAsync() => throw new NotImplementedException();
}
