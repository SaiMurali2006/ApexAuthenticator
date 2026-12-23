using System.Text;
using ZXing;
using ZXing.QrCode.Internal;
using QrEncoder = ZXing.QrCode.Internal.Encoder;

namespace ApexAuth.Core.Qr;

// Pixels are 32-bit BGRA, top-down, stride = Width * 4.
public sealed record PixelImage(byte[] Bgra, int Width, int Height);

public static class QrCodec
{
    // Above this, level M makes the modules too fine to scan comfortably from a small window.
    private const int MaxMediumBytes = 400;

    // Finds every QR code in the image, dark on light or inverted. The alpha channel is ignored.
    public static IReadOnlyList<string> Decode(PixelImage image)
    {
        if (image.Width <= 0 || image.Height <= 0) return [];
        if (image.Bgra.Length < (long)image.Width * image.Height * 4)
            throw new ArgumentException("The pixel buffer is smaller than the image.", nameof(image));
        return QrScanner.Scan(GrayImage.FromBgra(image));
    }

    // Module grid [row, column], true = dark, with no quiet zone.
    public static bool[,] Encode(string text)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        var level = Encoding.UTF8.GetByteCount(text) > MaxMediumBytes ? ErrorCorrectionLevel.L : ErrorCorrectionLevel.M;
        var hints = new Dictionary<EncodeHintType, object> { [EncodeHintType.CHARACTER_SET] = "UTF-8" };
        // Some phone cameras misread the encoding marker, and plain ASCII doesn't need it.
        if (Ascii.IsValid(text)) hints[EncodeHintType.DISABLE_ECI] = true;

        ByteMatrix matrix;
        try
        {
            matrix = QrEncoder.encode(text, level, hints).Matrix;
        }
        catch (WriterException e)
        {
            throw new ArgumentException("The text is too long for a QR code.", nameof(text), e);
        }

        var modules = new bool[matrix.Height, matrix.Width];
        for (var row = 0; row < matrix.Height; row++)
            for (var column = 0; column < matrix.Width; column++)
                modules[row, column] = matrix[column, row] == 1;
        return modules;
    }
}
