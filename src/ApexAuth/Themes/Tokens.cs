using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;

namespace ApexAuth.Themes;

// Theme brushes for code. Resources["key"] resolves by the app's theme, which is wrong once the window overrides it.
internal static class Tokens
{
    private static readonly AccessibilitySettings Accessibility = new();

    public static bool HighContrast => Accessibility.HighContrast;

    // Themes/Tokens.xaml itself.
    public static ResourceDictionary Root { get; } = Application.Current.Resources.MergedDictionaries.First(merged =>
        merged.ThemeDictionaries.TryGetValue("Default", out var theme) && ((ResourceDictionary)theme).ContainsKey("ApexAccentBrush"));

    public static ResourceDictionary Dictionary(string theme) => (ResourceDictionary)Root.ThemeDictionaries[theme];

    public static SolidColorBrush Brush(string key, ElementTheme theme) =>
        (SolidColorBrush)Dictionary(HighContrast ? "HighContrast" : theme == ElementTheme.Light ? "Light" : "Default")[key];
}
