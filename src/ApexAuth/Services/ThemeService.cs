using ApexAuth.Themes;
using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.System;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ApexAuth.Services;

public sealed class ThemeService(SettingsService settings)
{
    public static readonly string[] Presets = ["#7C73FF", "#3D8BFF", "#1FB6A8", "#27C065", "#FFB347", "#FF6B81", "#D26AFF", "#9C9C9C"];

    private static readonly Color White = Color.FromArgb(255, 255, 255, 255);
    private static readonly Color NearBlack = Color.FromArgb(255, 16, 17, 26);

    // Stock WinUI brushes that carry the accent. Every control template aliases one of these.
    private static readonly string[] FillKeys =
    [
        "AccentFillColorDefaultBrush", "AccentAAFillColorDefaultBrush", "AccentFillColorSelectedTextBackgroundBrush",
        "SystemFillColorAttentionBrush", "SystemControlHighlightAccentBrush", "SystemControlBackgroundAccentBrush",
        "SystemControlForegroundAccentBrush", "SystemControlHighlightListAccentLowBrush",
        "SystemControlHighlightListAccentMediumBrush", "SystemControlHighlightListAccentHighBrush",
    ];
    private static readonly string[] TextKeys =
    [
        "AccentTextFillColorPrimaryBrush", "AccentTextFillColorSecondaryBrush", "AccentTextFillColorTertiaryBrush",
        "SystemControlHyperlinkTextBrush",
    ];

    private Window? _window;
    private FrameworkElement? _root;
    private ThemeSettings? _system;
    private bool _highContrast;

    public Color Accent { get; private set; } = Parse(SettingsService.DefaultAccent);
    public bool IsDark => (_root?.ActualTheme ?? ElementTheme.Dark) == ElementTheme.Dark;
    public event Action? Changed;
    public SettingsService Settings => settings;

    // Applies theme + accent to the window (content, title bar buttons, backdrop) and follows Windows when set to System.
    public void Attach(Window window, FrameworkElement root)
    {
        _window = window;
        _root = root;
        if (TryParseHex(settings.Accent, out var accent)) Accent = accent;

        ApplyAccent();
        root.RequestedTheme = ToElementTheme(settings.Theme);
        if (MicaController.IsSupported()) window.SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };
        ApplyWindow();
        root.ActualThemeChanged += (_, _) => OnThemeChanged();

        _system = ThemeSettings.CreateForWindowId(window.AppWindow.Id);
        _highContrast = _system.HighContrast;
        _system.Changed += (sender, _) =>
        {
            if (sender.HighContrast == _highContrast) return;
            _highContrast = sender.HighContrast;
            OnThemeChanged();
        };
    }

    public void SetTheme(ThemeChoice choice)
    {
        if (settings.Theme == choice) return;
        settings.Theme = choice;
        if (_root is not null) _root.RequestedTheme = ToElementTheme(choice);
        settings.Save();
    }

    public bool TrySetAccent(string hex)
    {
        if (!TryParseHex(hex, out var color)) return false;
        if (color == Accent) return true;
        Accent = color;
        settings.Accent = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        ApplyAccent();
        Changed?.Invoke();
        settings.Save();
        return true;
    }

    public static bool TryParseHex(string hex, out Color color)
    {
        color = default;
        var digits = hex.AsSpan().Trim();
        if (digits.StartsWith("#")) digits = digits[1..];
        if (digits.Length != 6 || !uint.TryParse(digits, System.Globalization.NumberStyles.AllowHexSpecifier, null, out var rgb)) return false;
        color = Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    // Near-black or white, whichever reads better on the colour.
    // White wins from 3:1: the WCAG ratio overrates dark text on saturated mid-tones such as the default violet.
    public static Color OnColor(Color background) =>
        ColorMath.Contrast(White, background) >= 3 ? White : NearBlack;

    internal readonly record struct AccentPalette(Color Fill, Color FillHover, Color FillPressed, Color On, Color Text, Color Soft);

    // Colours are the opaque surfaces the accent is drawn on; soft chips sit on cards.
    // Guarantees 4.5:1 for On over every fill, and for Text over every surface and over Soft on a card.
    internal static AccentPalette BuildPalette(Color accent, bool dark, Color window, Color card, Color cardHover, Color overlay)
    {
        var fill = ColorMath.ReachContrast(accent, 1.5, lighten: dark, card, overlay);
        var on = OnColor(fill);
        fill = ColorMath.ReachContrast(fill, 4.6, lighten: on == NearBlack, on);
        // Hover moves away from the text colour, so contrast only grows.
        var step = on == White ? -0.035 : 0.035;

        var soft = ColorMath.WithAlpha(accent, dark ? (byte)0x29 : (byte)0x24);
        var text = ColorMath.ReachContrast(accent, 4.6, lighten: dark, window, card, cardHover, overlay, ColorMath.Over(soft, card));
        return new(fill, ColorMath.ShiftLightness(fill, step), ColorMath.ShiftLightness(fill, step * 2), on, text, soft);
    }

    private static XamlControlsResources Stock => Application.Current.Resources.MergedDictionaries.OfType<XamlControlsResources>().First();

    private void ApplyAccent()
    {
        foreach (var theme in new[] { "Default", "Light" })
        {
            var apex = Tokens.Dictionary(theme);
            var window = BrushIn(apex, "ApexWindowBrush").Color;
            var palette = BuildPalette(Accent, theme == "Default",
                window,
                ColorMath.Over(BrushIn(apex, "ApexCardBrush").Color, window),
                ColorMath.Over(BrushIn(apex, "ApexCardHoverBrush").Color, window),
                BrushIn(apex, "ApexOverlayBrush").Color);

            Set(apex, "ApexAccentBrush", palette.Fill);
            Set(apex, "ApexOnAccentBrush", palette.On);
            Set(apex, "ApexAccentSoftBrush", palette.Soft);
            Set(apex, "ApexAccentTextBrush", palette.Text);
            ApplySystemColors(apex, palette, theme == "Default");

            var controls = (ResourceDictionary)Stock.ThemeDictionaries[theme];
            foreach (var key in FillKeys) Set(controls, key, palette.Fill);
            foreach (var key in TextKeys) Set(controls, key, palette.Text);
            Set(controls, "AccentFillColorSecondaryBrush", palette.FillHover);
            Set(controls, "AccentFillColorTertiaryBrush", palette.FillPressed);
            Set(controls, "TextOnAccentFillColorPrimaryBrush", palette.On);
            Set(controls, "TextOnAccentFillColorSecondaryBrush", palette.On);
            Set(controls, "TextOnAccentFillColorSelectedTextBrush", palette.On);
        }
    }

    // Resolved by any template that reads the colours instead of the brushes, the first time it loads in each theme.
    private static void ApplySystemColors(ResourceDictionary theme, AccentPalette palette, bool dark)
    {
        theme["SystemAccentColor"] = palette.Fill;
        theme["SystemAccentColorLight1"] = dark ? palette.Fill : ColorMath.ShiftLightness(palette.Fill, 0.06);
        theme["SystemAccentColorLight2"] = dark ? palette.Fill : ColorMath.ShiftLightness(palette.Fill, 0.12);
        theme["SystemAccentColorLight3"] = dark ? palette.Text : ColorMath.ShiftLightness(palette.Fill, 0.18);
        theme["SystemAccentColorDark1"] = dark ? ColorMath.ShiftLightness(palette.Fill, -0.06) : palette.Fill;
        theme["SystemAccentColorDark2"] = dark ? ColorMath.ShiftLightness(palette.Fill, -0.12) : palette.Text;
        theme["SystemAccentColorDark3"] = dark ? ColorMath.ShiftLightness(palette.Fill, -0.18) : ColorMath.ShiftLightness(palette.Text, -0.06);
    }

    private void OnThemeChanged()
    {
        ApplyWindow();
        Changed?.Invoke();
    }

    private void ApplyWindow()
    {
        if (_window is null || _root is null) return;
        var tokens = Tokens.Dictionary(Tokens.HighContrast ? "HighContrast" : IsDark ? "Default" : "Light");

        if (_window.SystemBackdrop is null && _root is Panel panel) panel.Background = BrushIn(tokens, "ApexWindowBrush");

        var bar = _window.AppWindow.TitleBar;
        if (Tokens.HighContrast)
        {
            bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = null;
            bar.ButtonForegroundColor = bar.ButtonInactiveForegroundColor = null;
            bar.ButtonHoverBackgroundColor = bar.ButtonHoverForegroundColor = null;
            bar.ButtonPressedBackgroundColor = bar.ButtonPressedForegroundColor = null;
            return;
        }

        var text = BrushIn(tokens, "ApexTextBrush").Color;
        bar.PreferredTheme = IsDark ? TitleBarTheme.Dark : TitleBarTheme.Light;
        bar.ButtonBackgroundColor = Colors.Transparent;
        bar.ButtonInactiveBackgroundColor = Colors.Transparent;
        bar.ButtonForegroundColor = text;
        bar.ButtonHoverForegroundColor = text;
        bar.ButtonPressedForegroundColor = text;
        bar.ButtonInactiveForegroundColor = BrushIn(tokens, "ApexMutedTextBrush").Color;
        bar.ButtonHoverBackgroundColor = BrushIn(tokens, "ApexCardHoverBrush").Color;
        bar.ButtonPressedBackgroundColor = BrushIn(tokens, "ApexCardBrush").Color;
    }

    // Recolours the shared instance: every element and template that already uses the brush follows at once.
    private static void Set(ResourceDictionary dictionary, string key, Color color)
    {
        var brush = BrushIn(dictionary, key);
        brush.Color = color;
        brush.Opacity = 1;
    }

    private static SolidColorBrush BrushIn(ResourceDictionary dictionary, string key) => (SolidColorBrush)dictionary[key];

    private static ElementTheme ToElementTheme(ThemeChoice choice) => choice switch
    {
        ThemeChoice.Light => ElementTheme.Light,
        ThemeChoice.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    private static Color Parse(string hex) => TryParseHex(hex, out var color) ? color : default;
}
