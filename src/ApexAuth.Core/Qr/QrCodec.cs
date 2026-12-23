namespace ApexAuth.Core.Qr;

// Pixels are 32-bit BGRA, top-down, stride = Width * 4.
public sealed record PixelImage(byte[] Bgra, int Width, int Height);

public static class QrCodec
{
    public static IReadOnlyList<string> Decode(PixelImage image) => throw new NotImplementedException();
    // Module grid [row, column], true = dark, with no quiet zone.
    public static bool[,] Encode(string text) => throw new NotImplementedException();
}
