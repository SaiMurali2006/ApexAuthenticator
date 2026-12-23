using ZXing;
using ZXing.Common;
using ZXing.Multi.QrCode.Internal;
using ZXing.QrCode.Internal;

namespace ApexAuth.Core.Qr;

// ZXing finds the finder patterns and decodes the modules. The sampling in between is ours, see ReadFlat.
internal static class QrScanner
{
    // ZXing's grouping is cubic in the number of patterns, so a screen full of look-alikes would hang the scan.
    private const int MaxPatterns = 300;
    private const int MaxPerspectiveAttempts = 40;
    private const int MaxDoubledPixels = 40_000_000;

    private static readonly Dictionary<DecodeHintType, object> Hints = new()
    {
        [DecodeHintType.TRY_HARDER] = true,
        [DecodeHintType.CHARACTER_SET] = "UTF-8",
    };

    public static List<string> Scan(GrayImage image)
    {
        var inverted = image.Invert();
        List<Func<GrayImage>> variants = [() => image, () => inverted];
        // Doubling lets ZXing find patterns whose modules are only about two pixels wide.
        if (image.Pixels.Length <= MaxDoubledPixels) variants.AddRange([image.Double, inverted.Double]);
        return variants.AsParallel().AsOrdered().SelectMany(variant => ScanVariant(variant())).Distinct().ToList();
    }

    internal static List<string> ScanVariant(GrayImage gray)
    {
        var found = new List<string>();
        var source = new RGBLuminanceSource(gray.Pixels, gray.Width, gray.Height, RGBLuminanceSource.BitmapFormat.Gray8);
        if (new HybridBinarizer(source).BlackMatrix is not { } black) return found;

        var detector = new PerspectiveDetector(black);
        var attempts = 0;
        foreach (var info in FindPatterns(black))
        {
            var text = ReadFlat(gray, info);
            if (text is null && attempts++ < MaxPerspectiveAttempts) text = Decode(() => detector.Sample(info));
            if (text is not null) found.Add(text);
        }
        return found;
    }

    private static FinderPatternInfo[] FindPatterns(BitMatrix black)
    {
        var count = 0;
        try
        {
            return new MultiFinderPatternFinder(black, _ =>
            {
                if (++count > MaxPatterns) throw new TooManyPatternsException();
            }).findMulti(Hints);
        }
        catch (TooManyPatternsException)
        {
            return [];
        }
    }

    // Screenshots are never in perspective, so the three finder patterns fix the whole grid. ZXing's own sampler also
    // relies on the alignment pattern, which it often mistakes for nearby data when a module isn't a whole number of pixels.
    private static string? ReadFlat(GrayImage gray, FinderPatternInfo info)
    {
        var (corner, right, down) = (info.TopLeft, info.TopRight, info.BottomLeft);
        var module = (corner.EstimatedModuleSize + right.EstimatedModuleSize + down.EstimatedModuleSize) / 3;
        var modulesAcross = (ResultPoint.distance(corner, right) + ResultPoint.distance(corner, down)) / 2 / module + 7;
        var nearest = (int)Math.Round((modulesAcross - 17) / 4) * 4 + 17;
        foreach (var size in new[] { nearest, nearest + 4, nearest - 4, nearest + 8, nearest - 8 })
        {
            if (size is < 21 or > 177) continue;
            var steps = size - 7;
            var grid = new Grid(corner.X, corner.Y, (right.X - corner.X) / steps, (right.Y - corner.Y) / steps,
                (down.X - corner.X) / steps, (down.Y - corner.Y) / steps);
            // Both samples come from rings one module wide, so blur shifts them equally and the midpoint stays true.
            var threshold = (grid.Ring(gray, 3) + grid.Ring(gray, 2)) / 2;
            if (!HasTiming(gray, grid, size, threshold)) continue;

            var bits = new BitMatrix(size);
            for (var row = 0; row < size; row++)
                for (var column = 0; column < size; column++)
                    bits[column, row] = grid.Sample(gray, column, row) < threshold;
            if (Decode(() => bits) is { } text) return text;
        }
        return null;
    }

    // The alternating row and column between the finder patterns tell a real code of this size from a chance match.
    private static bool HasTiming(GrayImage gray, Grid grid, int size, float threshold)
    {
        var wrong = 0;
        for (var i = 8; i < size - 8; i++)
        {
            var dark = i % 2 == 0;
            if (grid.Sample(gray, i, 6) < threshold != dark) wrong++;
            if (grid.Sample(gray, 6, i) < threshold != dark) wrong++;
        }
        return wrong * 5 <= 2 * (size - 16);
    }

    // ZXing throws assorted exceptions, NullReferenceException among them, for codes with malformed content.
    // One bad code on the screen must not hide the others.
    private static string? Decode(Func<BitMatrix?> sample)
    {
        try
        {
            return sample() is { } bits && new Decoder().decode(bits, Hints)?.Text is { Length: > 0 } text ? text : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // Maps module (column, row) to pixels. The origin is the middle of the top-left finder pattern, module (3, 3).
    private readonly record struct Grid(float X, float Y, float ColumnX, float ColumnY, float RowX, float RowY)
    {
        public float Sample(GrayImage gray, int column, int row) => gray.At(
            X + (column - 3) * ColumnX + (row - 3) * RowX,
            Y + (column - 3) * ColumnY + (row - 3) * RowY);

        // Average of the four modules `distance` away from the middle of the top-left finder pattern.
        public float Ring(GrayImage gray, int distance) =>
            (Sample(gray, 3 - distance, 3) + Sample(gray, 3 + distance, 3) + Sample(gray, 3, 3 - distance) + Sample(gray, 3, 3 + distance)) / 4;
    }

    // For photos, where the code can be tilted.
    private sealed class PerspectiveDetector(BitMatrix black) : Detector(black)
    {
        public BitMatrix? Sample(FinderPatternInfo info) => processFinderPatternInfo(info)?.Bits;
    }

    private sealed class TooManyPatternsException : Exception;
}
