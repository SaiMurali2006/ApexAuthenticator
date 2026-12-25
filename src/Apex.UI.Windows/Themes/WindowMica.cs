using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Apex.UI;

// Mica in our own window colour. The stock one takes on so much of the wallpaper that the accent and the letter tiles can clash with it.
internal sealed partial class WindowMica : SystemBackdrop
{
    private readonly MicaController _controller = new() { Kind = MicaKind.Base, TintOpacity = 0.8f, LuminosityOpacity = 1 };

    public Color Tint { set => _controller.TintColor = _controller.FallbackColor = value; }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
        base.OnTargetConnected(target, root);
        _controller.SetSystemBackdropConfiguration(GetDefaultSystemBackdropConfiguration(target, root));
        _controller.AddSystemBackdropTarget(target);
    }

    // Windows keeps the configuration up to date by itself. The base method throws on every change of the theme, so don't call it.
    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        base.OnTargetDisconnected(target);
        _controller.RemoveSystemBackdropTarget(target);
    }
}
