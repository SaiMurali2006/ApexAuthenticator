using System.Text.RegularExpressions;

namespace Apex.Modules.Tests;

// Screens take every colour, font, text size, corner and movement from the shared modules, so that one change reaches every app.
public sealed class SharedLookTests
{
    private const string Colour = "colour", Font = "font", TextSize = "text size", Corner = "corner", Movement = "movement";

    private static readonly Dictionary<string, Regex> Rules = new()
    {
        [Colour] = new(@"(?<!&)#(?:[0-9A-Fa-f]{8}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{3,4})\b|\bColors\.(?!Transparent\b)|\b(?:Background|Foreground|Fill|Stroke|BorderBrush)=""(?!Transparent\b)[A-Za-z]"),
        [Font] = new("FontFamily"),
        [TextSize] = new(@"\bFontSize(?:""\s+Value)?\s*=\s*""?[\d.]"),
        [Corner] = new(@"\bCornerRadius(?:""\s+Value)?\s*=\s*(?:""|new\()?[\d.]|\bnew CornerRadius\([\d.]"),
        [Movement] = new(@"\bDampingRatio\b|\bPeriod\s*=(?!=)|\bDuration\s*=(?!=)|\bnew Spring\(|(?<=Spring[^;]*)\bnew\(\s*[\d.]+f?\s*,\s*[\d.]+f?\s*\)")
    };

    // How often a file may still do it. Lower a number when something moves to the shared modules. Never raise one.
    private static readonly Dictionary<(string File, string Rule), int> Exceptions = new()
    {
        // These can stay: a colour as an example for what to type, the accent of the sample, and the white behind a QR code.
        [("src/Apex.Shell.Windows/Views/SettingsView.xaml", Colour)] = 1,
        [("src/Apex.Shell.Windows/Views/SettingsView.xaml.cs", Colour)] = 1,
        [("samples/ApexSample/SampleHost.cs", Colour)] = 1,
        [("src/ApexAuth/Controls/QrImage.cs", Colour)] = 1,
        // These belong in the shared modules.
        [("src/Apex.Shell.Windows/Views/LockView.xaml", TextSize)] = 1,
        [("src/Apex.Shell.Windows/Views/SettingsView.xaml", TextSize)] = 1,
        [("src/Apex.Shell.Windows/Views/SettingsView.xaml", Corner)] = 3,
        [("src/Apex.Shell.Windows/Views/StrengthMeter.xaml", Corner)] = 8,
        [("src/Apex.Shell.Windows/Views/StrengthMeter.xaml.cs", Movement)] = 2,
        [("src/ApexAuth/Controls/AccountCard.xaml", TextSize)] = 3,
        [("src/ApexAuth/Controls/AccountCard.xaml", Corner)] = 1,
        [("src/ApexAuth/Controls/AccountCard.xaml", Movement)] = 1,
        [("src/ApexAuth/Controls/AccountCard.xaml.cs", TextSize)] = 1,
        [("src/ApexAuth/Controls/AccountCard.xaml.cs", Movement)] = 6,
        [("src/ApexAuth/Controls/QrImage.cs", Corner)] = 1,
        [("src/ApexAuth/Views/CardReorder.cs", Movement)] = 1,
        [("src/ApexAuth/Views/VaultView.xaml", TextSize)] = 4,
        [("src/ApexAuth/Views/VaultView.xaml", Corner)] = 1,
        [("samples/ApexSample/HomeView.xaml", TextSize)] = 3,
        [("samples/ApexSample/HomeView.xaml", Corner)] = 2,
    };

    [Fact]
    public void Screens_take_their_look_from_the_shared_modules()
    {
        var found = Module.All.Where(module => Module.Apps.Contains(module.Name) || module.Name == "Apex.Shell.Windows")
            .SelectMany(module => module.SourceFiles("*.xaml").Concat(module.SourceFiles("*.cs")))
            .Select(path => (Path: path, File: Path.GetRelativePath(Module.Repository, path).Replace('\\', '/')))
            .Where(file => !file.File.Contains("/Assets/"))
            .SelectMany(file =>
            {
                var text = File.ReadAllText(file.Path);
                return Rules.Select(rule => (file.File, Rule: rule.Key, Lines: rule.Value.Matches(text).Select(match => text.AsSpan(0, match.Index).Count('\n') + 1).ToList()));
            })
            .ToDictionary(result => (result.File, result.Rule), result => result.Lines);

        var problems = found.Keys.Union(Exceptions.Keys).Order().Select(key =>
        {
            var (lines, allowed) = (found.GetValueOrDefault(key, []), Exceptions.GetValueOrDefault(key));
            if (lines.Count > allowed)
                return $"{key.File} has {lines.Count} of its own for \"{key.Rule}\" where {allowed} are allowed, in line {string.Join(", ", lines)}. Take it from the shared modules: see \"Where to change what\" in docs/design.md.";
            if (lines.Count < allowed)
                return $"{key.File} has {(lines.Count == 0 ? "none" : $"only {lines.Count}")} left for \"{key.Rule}\". {(lines.Count == 0 ? "Remove its line" : $"Change its number from {allowed} to {lines.Count}")} in SharedLookTests.cs, so that it can't grow again.";
            return "";
        }).Where(problem => problem.Length > 0);
        var all = string.Join(Environment.NewLine, problems);
        Assert.True(all.Length == 0, all);
    }

    // A check that never finds anything proves nothing.
    [Theory]
    [InlineData(Colour, "Color=\"#7C73FF\"")]
    [InlineData(Colour, "Color=\"#0FFFFFFF\"")]
    [InlineData(Colour, "Foreground=\"White\"")]
    [InlineData(Colour, "new SolidColorBrush(Colors.Red)")]
    [InlineData(Font, "FontFamily=\"Arial\"")]
    [InlineData(TextSize, "FontSize=\"13\"")]
    [InlineData(TextSize, "FontSize = 13")]
    [InlineData(TextSize, "<Setter Property=\"FontSize\" Value=\"13\"/>")]
    [InlineData(Corner, "CornerRadius=\"4\"")]
    [InlineData(Corner, "<Setter Property=\"CornerRadius\" Value=\"4\"/>")]
    [InlineData(Corner, "Pick(new CornerRadius(4))")]
    [InlineData(Corner, "CornerRadius = new(4)")]
    [InlineData(Movement, "spin.DampingRatio = 0.7f;")]
    [InlineData(Movement, "spin.Period = TimeSpan.FromMilliseconds(75);")]
    [InlineData(Movement, "Spring slow = new Spring(0.5, 90);")]
    [InlineData(Movement, "Springs.SpringY(visual, 0, new(0.5, 42), 9);")]
    [InlineData(Movement, "Springs.SpringY(\n    visual, 0,\n    new(1, 30));")]
    [InlineData(Movement, "<BrushTransition Duration=\"0:0:0.12\"/>")]
    public void The_scan_finds_what_it_looks_for(string rule, string code) =>
        Assert.Equal([rule], Rules.Where(other => other.Value.IsMatch(code)).Select(other => other.Key));

    [Theory]
    [InlineData("<FontIcon Glyph=\"&#xE72B;\"/>")]
    [InlineData("Background=\"Transparent\" Foreground=\"{ThemeResource ApexTextBrush}\"")]
    [InlineData("AvatarColors.LetterFor(name); Colors.Transparent;")]
    [InlineData("CornerRadius=\"{StaticResource ControlCornerRadius}\"")]
    [InlineData("Springs.SpringY(visual, 0, Motion.Rise, 9);")]
    [InlineData("Springs.Shake(Error); SemaphoreSlim gate = new(1, 1);")]
    [InlineData("var period = TimeSpan.FromSeconds(account.Period);")]
    public void The_scan_leaves_the_rest_alone(string code) => Assert.DoesNotContain(Rules, rule => rule.Value.IsMatch(code));
}
