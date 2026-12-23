using Microsoft.UI.Xaml;
using Windows.UI;

namespace ApexAuth.Services;

public sealed class ThemeService(SettingsService settings)
{
    public static readonly string[] Presets = ["#7C73FF", "#3D8BFF", "#1FB6A8", "#27C065", "#FFB347", "#FF6B81", "#D26AFF", "#9C9C9C"];

    public Color Accent => throw new NotImplementedException();
    public bool IsDark => throw new NotImplementedException();
    public event Action? Changed { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }

    // Applies theme + accent to the window (content, title bar buttons, backdrop) and follows Windows when set to System.
    public void Attach(Window window, FrameworkElement root) => throw new NotImplementedException();
    public void SetTheme(ThemeChoice choice) => throw new NotImplementedException();
    public bool TrySetAccent(string hex) => throw new NotImplementedException();
    public static bool TryParseHex(string hex, out Color color) => throw new NotImplementedException();
    // Near-black or white, whichever reads better on the colour.
    public static Color OnColor(Color background) => throw new NotImplementedException();
    public SettingsService Settings => settings;
}
