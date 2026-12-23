using System.Globalization;
using System.Xml.Linq;
using Apex.Design;

namespace Apex.Modules.Tests;

// XAML can't read ThemeColors, so Tokens.xaml repeats its colours. Every other system's theme file needs a test like this one.
public sealed class ThemeCopyTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XDocument Tokens = XDocument.Load(Path.Combine(Module.Repository, "src", "Apex.UI.Windows", "Themes", "Tokens.xaml"));

    [Theory]
    [InlineData("Default")]
    [InlineData("Light")]
    public void Windows_theme_file_has_the_shared_colours(string key)
    {
        var expected = key == "Default" ? ThemeColors.Dark : ThemeColors.Light;
        var copies = Tokens.Descendants().Single(element => element.Name.LocalName == "ResourceDictionary" && (string?)element.Attribute(X + "Key") == key)
            .Elements().Where(element => element.Name.LocalName == "SolidColorBrush")
            .ToDictionary(element => (string)element.Attribute(X + "Key")!, element => (string)element.Attribute("Color")!);

        foreach (var property in typeof(ThemeColors).GetProperties().Where(property => property.PropertyType == typeof(Rgba) && !property.GetMethod!.IsStatic))
            Assert.Equal((property.Name, (Rgba)property.GetValue(expected)!), (property.Name, Parse(copies[$"Apex{property.Name}Brush"])));

        // The accent brushes start as the family's violet, for the moment before the app applies the user's own.
        var accent = expected.Accent(Rgba.TryParseHex(AccentPalette.Presets[0].Hex, out var violet) ? violet : default);
        Assert.Equal((accent.Fill, accent.On, accent.Soft, accent.Text),
            (Parse(copies["ApexAccentBrush"]), Parse(copies["ApexOnAccentBrush"]), Parse(copies["ApexAccentSoftBrush"]), Parse(copies["ApexAccentTextBrush"])));
    }

    // WinUI can look an alias up in the wrong theme and keep it. ThemeService.SharedKeys does the same job safely.
    [Fact]
    public void Windows_theme_file_has_no_aliases() =>
        Assert.DoesNotContain(Tokens.Descendants(), element => element.Name.LocalName == "StaticResource");

    // "#RRGGBB" or "#AARRGGBB"
    private static Rgba Parse(string xaml)
    {
        var value = uint.Parse(xaml.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new((byte)(value >> 16), (byte)(value >> 8), (byte)value, xaml.Length == 9 ? (byte)(value >> 24) : (byte)255);
    }
}
