using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Apex.Design;

namespace Apex.Modules.Tests;

// docs/design.md is handed to other projects without the code, so its tables have to say what the code does.
// A table is found by the name of its first column. A new colour, style, size or movement needs a new row there and nothing else.
public sealed class DesignDocumentTests
{
    private const string Unset = "–";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string Themes = Path.Combine(Module.Repository, "src", "Apex.UI.Windows", "Themes");
    private static readonly XDocument Tokens = XDocument.Load(Path.Combine(Themes, "Tokens.xaml"));
    private static readonly XDocument Styles = XDocument.Load(Path.Combine(Themes, "Styles.xaml"));
    private static readonly ILookup<string, Row> Tables = ReadTables(File.ReadLines(Path.Combine(Module.Repository, "docs", "design.md")));

    // Columns of the tables with styles, and the setters they repeat.
    private static readonly Dictionary<string, string[]> Setters = new()
    {
        ["Size"] = ["FontSize"], ["Line height"] = ["LineHeight"], ["Weight"] = ["FontWeight"], ["Font"] = ["FontFamily"], ["Colour"] = ["Foreground"],
        ["Corner"] = ["CornerRadius"], ["Height"] = ["Height", "MinHeight"], ["Padding"] = ["Padding"], ["Press"] = ["ui:Bounce.Press"]
    };

    [Fact]
    public void Fixed_colours_match()
    {
        var colours = ColoursOf(typeof(ThemeColors));
        AssertListed("Colour", colours.Select(colour => colour.Name));
        AssertSame(colours.SelectMany(colour => new[]
        {
            ($"{colour.Name}, dark", Find("Colour", colour.Name)["Dark"], Hex(colour.GetValue(ThemeColors.Dark))),
            ($"{colour.Name}, light", Find("Colour", colour.Name)["Light"], Hex(colour.GetValue(ThemeColors.Light)))
        }));
    }

    [Fact]
    public void Colours_of_the_OLED_theme_match()
    {
        var changed = ColoursOf(typeof(ThemeColors)).Where(colour => !Equals(colour.GetValue(ThemeColors.Oled), colour.GetValue(ThemeColors.Dark))).ToList();
        AssertListed("Changed colour", changed.Select(colour => colour.Name));
        AssertSame(changed.Select(colour => (colour.Name, Find("Changed colour", colour.Name)["OLED"], Hex(colour.GetValue(ThemeColors.Oled)))));
    }

    [Fact]
    public void Accent_colours_match()
    {
        AssertListed("Accent colour", ColoursOf(typeof(AccentPalette)).Select(colour => colour.Name));
        AssertListed("Preset", AccentPalette.Presets.Select(preset => preset.Name));
        AssertSame(AccentPalette.Presets.SelectMany(preset =>
        {
            var row = Find("Preset", preset.Name);
            Assert.True(Rgba.TryParseHex(preset.Hex, out var accent));
            var (dark, light) = (ThemeColors.Dark.Accent(accent), ThemeColors.Light.Accent(accent));
            return new (string Column, string Code)[]
            {
                ("Accent", preset.Hex), ("Dark fill", Hex(dark.Fill)), ("Dark on", Hex(dark.On)), ("Dark text", Hex(dark.Text)),
                ("Light fill", Hex(light.Fill)), ("Light on", Hex(light.On)), ("Light text", Hex(light.Text))
            }.Select(value => ($"{preset.Name}, {value.Column}", row[value.Column], value.Code));
        }));
    }

    [Fact]
    public void Every_brush_on_Windows_is_listed()
    {
        var listed = Rows("Colour").Select(row => $"Apex{row.Name}Brush").Concat(Rows("Accent colour").Select(row => row["Brush on Windows"]).Where(name => name.Length > 0));
        var brushes = Tokens.Descendants().Where(element => element.Name.LocalName == "SolidColorBrush").Select(element => (string)element.Attribute(X + "Key")!)
            .Where(key => key.StartsWith("Apex", StringComparison.Ordinal)).Distinct();
        AssertNone(brushes.Except(listed).Select(brush => $"{brush} is in Tokens.xaml, but no table of colours in docs/design.md has it."));
    }

    [Fact]
    public void Letter_tiles_match() => AssertSame(Rows("Tile").SelectMany(row =>
    {
        var (dark, light) = (AvatarColors.For(row.Name, true), AvatarColors.For(row.Name, false));
        return new (string Column, Rgba Code)[] { ("Dark fill", dark.Fill), ("Dark text", dark.Text), ("Light fill", light.Fill), ("Light text", light.Text) }
            .Select(value => ($"Tile {row.Name}, {value.Column}", row[value.Column], Hex(value.Code)));
    }));

    [Fact]
    public void Styles_match()
    {
        var rows = Rows("Style").ToList();
        AssertNone(Setters.Keys.Where(column => !rows.Any(row => row.Has(column))).Select(column => $"No table of styles in docs/design.md has the column \"{column}\" any more, so nothing checks it."));
        AssertNone(rows.Where(row => FindStyle(row.Name) is null).Select(row => $"{row.Name} is in docs/design.md, but not in Styles.xaml."));
        AssertSame(rows.SelectMany(row => Setters.Where(column => row.Has(column.Key)).Select(column =>
        {
            var value = column.Value.Select(property => ValueOf(FindStyle(row.Name), property)).FirstOrDefault(value => value is not null);
            var document = row[column.Key];
            // Leaving the weight to the system means a normal one.
            if (column.Key == "Weight" && document == "Normal") value ??= document;
            return ($"{row.Name}, {column.Key}", document, value is null ? Unset : Regex.Replace(value, @"^\{ThemeResource Apex(\w+)Brush\}$", "$1"));
        })));
    }

    [Fact]
    public void Sizes_of_stock_controls_match() => AssertSame(Rows("Key").Select(row =>
    {
        var values = Tokens.Descendants().Where(element => (string?)element.Attribute(X + "Key") == row.Name).Select(element => element.Value).Distinct();
        return (row.Name, row["Value"], string.Join(" or ", values.DefaultIfEmpty("nothing")));
    }));

    [Fact]
    public void Movements_match()
    {
        var movements = typeof(Motion).GetMembers(BindingFlags.Public | BindingFlags.Static).Select(member => (member.Name, Value: member switch
        {
            PropertyInfo property => property.GetValue(null),
            FieldInfo field => field.GetValue(null),
            _ => null
        })).Where(movement => movement.Value is not null).ToList();
        var springs = movements.Where(movement => movement.Value is Spring).Select(movement => (movement.Name, Value: (Spring)movement.Value!)).ToList();
        var numbers = movements.Where(movement => movement.Value is not Spring).ToList();

        AssertListed("Spring", springs.Select(spring => spring.Name));
        AssertListed("Movement", numbers.Select(number => number.Name));
        AssertSame(springs.SelectMany(spring => new[]
        {
            ($"{spring.Name}, damping", Find("Spring", spring.Name)["Damping"], Number(spring.Value.Damping)),
            ($"{spring.Name}, period", Find("Spring", spring.Name)["Period"], Number(spring.Value.PeriodMs) + " ms")
        }).Concat(numbers.Select(number => (number.Name, Regex.Replace(Find("Movement", number.Name)["Value"], @"\s*(ms|px|%)$", ""), Number(number.Value!)))));
    }

    // Reading the document

    private sealed record Row(string Name, IReadOnlyDictionary<string, string> Cells)
    {
        public bool Has(string column) => Cells.ContainsKey(column);
        public string this[string column] => Cells.TryGetValue(column, out var cell) ? cell : throw new FormatException($"docs/design.md: the row \"{Name}\" needs a column \"{column}\".");
    }

    private static ILookup<string, Row> ReadTables(IEnumerable<string> lines)
    {
        var rows = new List<(string Table, Row Row)>();
        string[]? header = null;
        foreach (var line in lines)
        {
            if (!line.StartsWith('|')) { header = null; continue; }
            var cells = line.Trim().Trim('|').Split('|').Select(cell => cell.Trim().Trim('`')).ToArray();
            if (header is null) { header = cells; continue; }
            if (cells[0].StartsWith("---", StringComparison.Ordinal)) continue;
            if (cells.Length != header.Length) throw new FormatException($"docs/design.md: this row has {cells.Length} cells instead of {header.Length}: {line}");
            rows.Add((header[0], new Row(cells[0], header.Zip(cells).DistinctBy(pair => pair.First).ToDictionary(pair => pair.First, pair => pair.Second))));
        }
        return rows.ToLookup(row => row.Table, row => row.Row);
    }

    private static IEnumerable<Row> Rows(string table) =>
        Tables.Contains(table) ? Tables[table] : throw new FormatException($"docs/design.md has no table with \"{table}\" as its first column.");

    private static Row Find(string table, string name) => Rows(table).First(row => row.Name == name);

    // Reading the code

    private static List<PropertyInfo> ColoursOf(Type type) =>
        [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.PropertyType == typeof(Rgba))];

    // A style without a key belongs to every control of its type.
    private static XElement? FindStyle(string name) => Styles.Root!.Elements().Where(element => element.Name.LocalName == "Style")
        .SingleOrDefault(style => ((string?)style.Attribute(X + "Key") ?? (string)style.Attribute("TargetType")!) == name);

    private static string? ValueOf(XElement? style, string property)
    {
        if (style is null) return null;
        var setter = style.Elements().FirstOrDefault(element => element.Name.LocalName == "Setter" && (string?)element.Attribute("Property") == property);
        if (setter is not null) return (string?)setter.Attribute("Value");
        var parent = Regex.Match((string?)style.Attribute("BasedOn") ?? "", @"^\{StaticResource (\w+)\}$");
        return parent.Success ? ValueOf(FindStyle(parent.Groups[1].Value), property) : null;
    }

    // As in CSS: the opacity comes last, and only if it isn't full.
    private static string Hex(object? value) => value is Rgba color ? color.ToHex() + (color.A == 255 ? "" : color.A.ToString("X2", CultureInfo.InvariantCulture)) : "";

    private static string Number(object value) => Convert.ToDecimal(value, CultureInfo.InvariantCulture).ToString("0.######", CultureInfo.InvariantCulture);

    // Comparing

    private static void AssertListed(string table, IEnumerable<string> code)
    {
        var (names, rows) = (code.ToList(), Rows(table).Select(row => row.Name).ToList());
        AssertNone(names.Except(rows).Select(name => $"{name} is in the code, but the table \"{table}\" in docs/design.md has no row for it.")
            .Concat(rows.Except(names).Select(name => $"{name} is in the table \"{table}\" in docs/design.md, but not in the code."))
            .Concat(rows.CountBy(name => name).Where(name => name.Value > 1).Select(name => $"{name.Key} has {name.Value} rows in the table \"{table}\" in docs/design.md.")));
    }

    private static void AssertSame(IEnumerable<(string What, string Document, string Code)> values) =>
        AssertNone(values.Where(value => value.Document != value.Code).Select(value => $"{value.What}: docs/design.md says {value.Document}, the code says {value.Code}."));

    private static void AssertNone(IEnumerable<string> problems)
    {
        var all = string.Join(Environment.NewLine, problems);
        Assert.True(all.Length == 0, all);
    }
}
