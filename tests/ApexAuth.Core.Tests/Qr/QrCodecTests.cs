using System.Diagnostics;
using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;
using ApexAuth.Core.Qr;
using ZXing.Common;
using ZXing.Common.ReedSolomon;
using ZXing.QrCode.Internal;

namespace ApexAuth.Core.Tests.Qr;

public sealed class QrCodecTests
{
    private const string Uri = "otpauth://totp/Example:alice@example.com?secret=JBSWY3DPEHPK3PXP&issuer=Example";

    private static readonly string Transfer = GoogleMigration.Build(
        Enumerable.Range(0, 10).Select(i => new Account { Issuer = $"Issuer {i}", Name = $"user{i}@example.com", Secret = new byte[20] }).ToList(), out _)[0];

    private static PixelImage Render(bool[,] modules, float scale, bool inverted = false)
    {
        var size = (int)Canvas.SizeOf(modules, scale) + 21;
        return new Canvas(size, size, inverted ? (byte)0 : (byte)255).DrawCode(modules, 10.3f, 10.3f, scale, inverted).ToImage();
    }

    [Theory]
    [InlineData(2f)]
    [InlineData(2.5f)]
    [InlineData(3f)]
    [InlineData(3.4f)]
    [InlineData(4f)]
    [InlineData(5.5f)]
    [InlineData(6.3f)]
    [InlineData(8f)]
    [InlineData(13.7f)]
    [InlineData(18f)]
    public void RoundTripsAtEveryScale(float scale)
    {
        foreach (var text in new[] { Uri, Transfer })
        {
            var modules = QrCodec.Encode(text);
            Assert.Equal([text], QrCodec.Decode(Render(modules, scale)));
            Assert.Equal([text], QrCodec.Decode(Render(modules, scale, inverted: true)));
        }
    }

    [Theory]
    [InlineData("a")]
    [InlineData("HELLO WORLD 123")]
    [InlineData("0123456789")]
    [InlineData("Ünïcödé 日本 🔑")]
    public void RoundTripsText(string text) => Assert.Equal([text], QrCodec.Decode(Render(QrCodec.Encode(text), 4)));

    [Fact]
    public void EncodesWithoutQuietZone()
    {
        var modules = QrCodec.Encode(Uri);
        var size = modules.GetLength(0);
        Assert.Equal(size, modules.GetLength(1));
        Assert.Equal(1, size % 4);
        foreach (var (row, column) in new[] { (0, 0), (0, size - 7), (size - 7, 0) })
            for (var i = 0; i < 7; i++)
            {
                Assert.True(modules[row, column + i]);
                Assert.True(modules[row + i, column]);
            }
        // The standard fixes this module as dark; it would be elsewhere if rows and columns were swapped.
        Assert.True(modules[size - 8, 8]);
    }

    [Fact]
    public void UsesLowerErrorCorrectionForLongText()
    {
        Assert.True(QrCodec.Encode(new string('a', 401)).GetLength(0) < QrCodec.Encode(new string('a', 400)).GetLength(0));
        Assert.Equal(177, QrCodec.Encode(new string('a', 2953)).GetLength(0));
        Assert.Throws<ArgumentException>(() => QrCodec.Encode(new string('a', 2954)));
        Assert.Throws<ArgumentException>(() => QrCodec.Encode(""));
    }

    [Fact]
    public void FindsEveryCodeInABusyScreenshot()
    {
        var canvas = new Canvas(3840, 2160).DrawClutter(1);
        var expected = new List<string>();
        var left = 40f;
        foreach (var scale in new[] { 2f, 2.6f, 3f, 4.4f, 7.3f, 12f, 18f })
        {
            var normal = $"{Uri}&n={expected.Count}";
            var modules = QrCodec.Encode(normal);
            canvas.DrawCode(modules, left, 60, scale);
            expected.Add(normal);

            var inverted = $"{Uri}&n={expected.Count}";
            canvas.DrawCode(QrCodec.Encode(inverted), left, 1200, scale, inverted: true);
            expected.Add(inverted);
            left += Canvas.SizeOf(modules, scale) + 20;
        }
        Assert.Equal(expected.Order(), QrCodec.Decode(canvas.ToImage()).Order());
    }

    [Fact]
    public void ReportsARepeatedCodeOnce()
    {
        var modules = QrCodec.Encode(Uri);
        var canvas = new Canvas(700, 400).DrawCode(modules, 20, 20, 4).DrawCode(modules, 340, 60, 5);
        Assert.Equal([Uri], QrCodec.Decode(canvas.ToImage()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GivesUpQuicklyWithoutACode(bool dark)
    {
        var image = new Canvas(3840, 2160, dark ? (byte)0 : (byte)255).DrawClutter(2, dark).ToImage();
        var watch = Stopwatch.StartNew();
        Assert.Empty(QrCodec.Decode(image));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(8), watch.Elapsed.ToString());
    }

    [Theory]
    [InlineData(250)]
    [InlineData(5000)]
    public void BoundsWorkOnLookAlikePatterns(int count)
    {
        var canvas = new Canvas(3840, 2160);
        for (var i = 0; i < count; i++)
        {
            var (x, y) = (5 + i % 150 * 25, 5 + i / 150 * 25);
            canvas.Fill(x, y, 14, 14, 0);
            canvas.Fill(x + 2, y + 2, 10, 10, 255);
            canvas.Fill(x + 4, y + 4, 6, 6, 0);
        }
        var watch = Stopwatch.StartNew();
        Assert.Empty(QrCodec.Decode(canvas.ToImage()));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(8), watch.Elapsed.ToString());
    }

    [Fact]
    public void SkipsCodesWithMalformedContent()
    {
        var random = new Random(4);
        for (var i = 0; i < 60; i++)
        {
            var canvas = new Canvas(520, 260).DrawCode(QrCodec.Encode(Uri), 0, 0, 4).DrawCode(MalformedCode(random, i), 260, 0, 5);
            Assert.Contains(Uri, QrCodec.Decode(canvas.ToImage()));
        }
    }

    // A version 1-L code whose error correction is valid but whose content is random.
    private static bool[,] MalformedCode(Random random, int index)
    {
        const int DataBytes = 19, CorrectionBytes = 7, Size = 21;
        var codewords = new int[DataBytes + CorrectionBytes];
        for (var i = 0; i < DataBytes; i++) codewords[i] = random.Next(256);
        new ReedSolomonEncoder(GenericGF.QR_CODE_FIELD_256).encode(codewords, CorrectionBytes);
        var bits = new BitArray();
        foreach (var codeword in codewords) bits.appendBits(codeword, 8);

        var matrix = new ByteMatrix(Size, Size);
        MatrixUtil.buildMatrix(bits, ErrorCorrectionLevel.L, ZXing.QrCode.Internal.Version.getVersionForNumber(1), index % 8, matrix);
        var modules = new bool[Size, Size];
        for (var row = 0; row < Size; row++)
            for (var column = 0; column < Size; column++)
                modules[row, column] = matrix[column, row] == 1;
        return modules;
    }

    [Fact]
    public void HandlesDegenerateImages()
    {
        Assert.Empty(QrCodec.Decode(new PixelImage([], 0, 0)));
        Assert.Throws<ArgumentException>(() => QrCodec.Decode(new PixelImage(new byte[10], 2, 2)));
        var random = new Random(9);
        foreach (var (width, height) in new[] { (1, 1), (1, 60), (60, 1), (7, 7), (39, 40), (41, 43), (64, 64) })
        {
            var pixels = new byte[width * height * 4];
            Assert.Empty(QrCodec.Decode(new PixelImage(pixels, width, height)));
            random.NextBytes(pixels);
            Assert.Empty(QrCodec.Decode(new PixelImage(pixels, width, height)));
        }
    }
}
