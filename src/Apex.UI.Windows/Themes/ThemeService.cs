using Apex.Design;
using Microsoft.UI;
using Microsoft.UI.System;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Apex.UI;

// Applies a theme and an accent colour to the app's window and to every control in it. Remembering the choice is up to the caller.
public sealed class ThemeService(ThemeChoice choice, Rgba accent)
{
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

    // WinUI's names for colours that are ours. An alias in Tokens.xaml can't do this: WinUI looks it up in whichever theme shows when the
    // dictionary is first changed, so picking an accent in the dark theme would leave dark dialogs in the light one.
    private static readonly (string Stock, string Ours)[] SharedKeys =
    [
        ("ContentDialogBackground", "ApexOverlayBrush"), ("ContentDialogBorderBrush", "ApexCardStrokeBrush"),
        ("ButtonBackground", "ApexButtonBrush"), ("ButtonBackgroundPointerOver", "ApexButtonHoverBrush"),
        ("ButtonBackgroundPressed", "ApexButtonPressedBrush"), ("ButtonBackgroundDisabled", "ApexButtonPressedBrush"),
        ("TextControlBackground", "ApexFieldBrush"), ("TextControlBackgroundPointerOver", "ApexFieldBrush"),
        ("TextControlBackgroundFocused", "ApexFieldBrush"), ("TextControlBorderBrush", "ApexFieldStrokeBrush"),
        ("TextControlBorderBrushPointerOver", "ApexFieldStrokeBrush"), ("ComboBoxBackground", "ApexFieldBrush"),
        ("ComboBoxBackgroundPointerOver", "ApexCardHoverBrush"), ("ComboBoxBackgroundPressed", "ApexCardHoverBrush"),
        ("ComboBoxBorderBrush", "ApexFieldStrokeBrush"), ("ComboBoxBorderBrushPointerOver", "ApexFieldStrokeBrush"),
        ("ComboBoxBorderBrushPressed", "ApexFieldStrokeBrush"), ("SliderTrackFill", "ApexTrackBrush"),
        ("SliderTrackFillPointerOver", "ApexTrackBrush"), ("SliderTrackFillPressed", "ApexTrackBrush"),
        ("ToggleSwitchFillOff", "ApexTrackBrush"), ("ToggleSwitchFillOffPointerOver", "ApexTrackBrush"),
        ("ToggleSwitchFillOffPressed", "ApexTrackBrush"), ("ToggleSwitchStrokeOff", "ApexFieldStrokeBrush"),
        ("ToggleSwitchStrokeOffPointerOver", "ApexFieldStrokeBrush"), ("ToggleSwitchStrokeOffPressed", "ApexFieldStrokeBrush"),
        ("TextControlBorderBrushFocused", "ApexAccentTextBrush"), ("TextControlHeaderForeground", "ApexTextBrush"),
    ];

    private Window? _window;
    private Panel? _root;
    private ThemeSettings? _system;
    private bool _highContrast;

    public Rgba Accent { get; private set; } = accent;
    public bool IsDark => (_root?.ActualTheme ?? ElementTheme.Dark) == ElementTheme.Dark;
    public event Action? Changed;

    // Applies theme + accent to the window (content, title bar buttons) and follows Windows when set to System.
    public void Attach(Window window, Panel root)
    {
        _window = window;
        _root = root;

        ShareColours();
        ApplyColours();
        root.RequestedTheme = ToElementTheme(choice);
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

    public void SetTheme(ThemeChoice theme)
    {
        choice = theme;
        if (_root is null) return;
        ApplyColours();
        // To WinUI, dark and OLED are the same theme, so it doesn't announce a change from one to the other.
        ApplyWindow();
        _root.RequestedTheme = ToElementTheme(theme);
    }

    public void SetAccent(Rgba color)
    {
        if (color == Accent) return;
        Accent = color;
        ApplyAccent();
        Changed?.Invoke();
    }

    private static XamlControlsResources Stock => Application.Current.Resources.MergedDictionaries.OfType<XamlControlsResources>().First();

    private static void ShareColours()
    {
        foreach (var theme in new[] { "Default", "Light" })
        {
            var apex = Tokens.Dictionary(theme);
            foreach (var (stock, ours) in SharedKeys) apex[stock] = apex[ours];
        }
    }

    private ThemeColors DarkColors => choice == ThemeChoice.Oled ? ThemeColors.Oled : ThemeColors.Dark;

    private void ApplyColours()
    {
        var dark = Tokens.Dictionary("Default");
        Set(dark, "ApexWindowBrush", DarkColors.Window);
        Set(dark, "ApexOverlayBrush", DarkColors.Overlay);
        Set(dark, "ApexToastBrush", DarkColors.Toast);
        ApplyAccent();
    }

    private void ApplyAccent()
    {
        foreach (var theme in new[] { "Default", "Light" })
        {
            var apex = Tokens.Dictionary(theme);
            var palette = (theme == "Default" ? DarkColors : ThemeColors.Light).Accent(Accent);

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
        theme["SystemAccentColor"] = palette.Fill.ToColor();
        theme["SystemAccentColorLight1"] = (dark ? palette.Fill : ColorMath.ShiftLightness(palette.Fill, 0.06)).ToColor();
        theme["SystemAccentColorLight2"] = (dark ? palette.Fill : ColorMath.ShiftLightness(palette.Fill, 0.12)).ToColor();
        theme["SystemAccentColorLight3"] = (dark ? palette.Text : ColorMath.ShiftLightness(palette.Fill, 0.18)).ToColor();
        theme["SystemAccentColorDark1"] = (dark ? ColorMath.ShiftLightness(palette.Fill, -0.06) : palette.Fill).ToColor();
        theme["SystemAccentColorDark2"] = (dark ? ColorMath.ShiftLightness(palette.Fill, -0.12) : palette.Text).ToColor();
        theme["SystemAccentColorDark3"] = (dark ? ColorMath.ShiftLightness(palette.Fill, -0.18) : ColorMath.ShiftLightness(palette.Text, -0.06)).ToColor();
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

        _root.Background = BrushIn(tokens, "ApexWindowBrush");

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
    private static void Set(ResourceDictionary dictionary, string key, Rgba color)
    {
        var brush = BrushIn(dictionary, key);
        brush.Color = color.ToColor();
        brush.Opacity = 1;
    }

    private static SolidColorBrush BrushIn(ResourceDictionary dictionary, string key) => (SolidColorBrush)dictionary[key];

    private static ElementTheme ToElementTheme(ThemeChoice choice) => choice switch
    {
        ThemeChoice.Light => ElementTheme.Light,
        ThemeChoice.Dark or ThemeChoice.Oled => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };
}
