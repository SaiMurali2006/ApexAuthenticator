using System.Runtime.InteropServices.WindowsRuntime;
using Apex.Qr;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace ApexAuth.Controls;

// Always dark-on-white with a quiet zone so phones can scan it in dark mode.
public sealed partial class QrImage : UserControl
{
    private const int QuietModules = 4;

    private readonly Image _image = new()
    {
        Stretch = Stretch.Fill,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };
    private bool[,]? _modules;
    private XamlRoot? _xamlRoot;

    public QrImage()
    {
        IsTabStop = false;
        MaxWidth = MaxHeight = 264;
        Content = new Border { Background = new SolidColorBrush(Colors.White), CornerRadius = (CornerRadius)Application.Current.Resources["OverlayCornerRadius"], Child = _image };
        AutomationProperties.SetName(_image, "QR code");
        SizeChanged += (_, _) => Render();
        Loaded += (_, _) =>
        {
            _xamlRoot = XamlRoot;
            _xamlRoot.Changed += OnXamlRootChanged;
            Render();
        };
        Unloaded += (_, _) =>
        {
            if (_xamlRoot is not null) _xamlRoot.Changed -= OnXamlRootChanged;
            _xamlRoot = null;
        };
    }

    public void Show(string payload)
    {
        _modules = QrCodec.Encode(payload);
        Render();
    }

    public void Clear()
    {
        if (_modules is not null) Array.Clear(_modules);
        _modules = null;
        if (_image.Source is WriteableBitmap bitmap)
        {
            bitmap.PixelBuffer.AsStream().Write(new byte[bitmap.PixelBuffer.Length]);
            bitmap.Invalidate();
        }
        _image.Source = null;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var side = Math.Min(Math.Min(availableSize.Width, availableSize.Height), Math.Min(MaxWidth, MaxHeight));
        var square = new Size(side, side);
        base.MeasureOverride(square);
        return square;
    }

    // One bitmap pixel per screen pixel and a whole number of pixels per module, so nothing is ever resampled.
    private void Render()
    {
        if (_modules is null || XamlRoot is null || ActualWidth == 0) return;
        var scale = XamlRoot.RasterizationScale;
        var count = _modules.GetLength(0);
        var module = Math.Max(1, (int)(Math.Min(ActualWidth, ActualHeight) * scale) / (count + QuietModules * 2));
        var side = count * module;

        var pixels = new byte[side * side * 4];
        Array.Fill(pixels, (byte)255);
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                if (_modules[y / module, x / module]) pixels.AsSpan((y * side + x) * 4, 3).Clear();
            }
        }

        var bitmap = new WriteableBitmap(side, side);
        using (var stream = bitmap.PixelBuffer.AsStream()) stream.Write(pixels);
        Array.Clear(pixels);
        bitmap.Invalidate();
        _image.Source = bitmap;
        _image.Width = _image.Height = side / scale;
    }

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Render();
}
