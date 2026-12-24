using Apex.Design;
using Apex.UI;
using Apex.Vault;
using ApexPass.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Views;

// Makes passwords and shows how strong they are. The button that uses one is there only when someone listens to Used.
public sealed partial class GeneratorPanel : UserControl
{
    // Keeps the line breaks out of random characters: they would come after every symbol and leave short lines.
    private const char WordJoiner = '\u2060';
    private static readonly Spring Spin = new(0.7, 75);
    private static readonly (string Name, string Text)[] Separators = [("Hyphen", "-"), ("Dot", "."), ("Underscore", "_"), ("Space", " ")];

    public GeneratorPanel()
    {
        InitializeComponent();
        var defaults = new GeneratorOptions();
        (LengthSlider.Minimum, LengthSlider.Maximum, LengthSlider.Value) = (PasswordGenerator.MinLength, PasswordGenerator.MaxLength, defaults.Length);
        (WordCountSlider.Minimum, WordCountSlider.Maximum, WordCountSlider.Value) = (PasswordGenerator.MinWords, PasswordGenerator.MaxWords, defaults.WordCount);
        (CapitalsSwitch.IsOn, DigitsSwitch.IsOn, SymbolsSwitch.IsOn, EasySwitch.IsOn) = (defaults.Capitals, defaults.Digits, defaults.Symbols, defaults.EasyToRead);
        (CapitaliseSwitch.IsOn, AddDigitSwitch.IsOn) = (defaults.CapitaliseWords, defaults.AddDigit);
        foreach (var separator in Separators) SeparatorBox.Items.Add(separator.Name);
        SeparatorBox.SelectedIndex = Array.FindIndex(Separators, separator => separator.Text == defaults.Separator);

        // Only now, because setting the values above raises the same events.
        foreach (var slider in new[] { LengthSlider, WordCountSlider }) slider.ValueChanged += (_, _) => Renew();
        foreach (var option in new[] { CapitalsSwitch, DigitsSwitch, SymbolsSwitch, EasySwitch, CapitaliseSwitch, AddDigitSwitch }) option.Toggled += (_, _) => Renew();
        SeparatorBox.SelectionChanged += (_, _) => Renew();
        WordsChoice.Checked += (_, _) => Renew();
        CharactersChoice.Checked += (_, _) => Renew();
        Loaded += (_, _) =>
        {
            UseButton.Visibility = ViewHelpers.Visible(Used is not null);
            UseColumn.Width = Used is null ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        };
        Renew();
    }

    public event Action<string>? Used;

    public string Result { get; private set; } = "";

    private GeneratorOptions Options => new()
    {
        Words = WordsChoice.IsChecked == true,
        Length = (int)LengthSlider.Value,
        Capitals = CapitalsSwitch.IsOn,
        Digits = DigitsSwitch.IsOn,
        Symbols = SymbolsSwitch.IsOn,
        EasyToRead = EasySwitch.IsOn,
        WordCount = (int)WordCountSlider.Value,
        Separator = Separators[SeparatorBox.SelectedIndex].Text,
        CapitaliseWords = CapitaliseSwitch.IsOn,
        AddDigit = AddDigitSwitch.IsOn
    };

    private void Renew()
    {
        var options = Options;
        Result = PasswordGenerator.Create(options);
        ResultText.Text = options.Words ? Result : string.Join(WordJoiner, Result.AsEnumerable());
        Meter.Update(Judge(PasswordGenerator.Bits(options)));
        LengthText.Text = $"{options.Length}";
        WordCountText.Text = $"{options.WordCount}";
        CharacterOptions.Visibility = ViewHelpers.Visible(!options.Words);
        WordOptions.Visibility = ViewHelpers.Visible(options.Words);
    }

    // The same limits as PasswordStrength, so a level means the same everywhere.
    private static StrengthResult Judge(double bits) => bits switch
    {
        < 35 => new(StrengthLevel.Weak, bits, "Make it longer."),
        < 45 => new(StrengthLevel.Fair, bits, "Make it longer."),
        < 65 => new(StrengthLevel.Good, bits, "Make it longer for important accounts."),
        _ => new(StrengthLevel.Strong, bits, "This password is hard to guess.")
    };

    private void OnNew(object sender, RoutedEventArgs e)
    {
        Renew();
        Springs.Pulse(ResultText);
        if (!Springs.Enabled) return;
        var icon = Springs.VisualOf(NewIcon);
        var spin = icon.Compositor.CreateSpringScalarAnimation();
        (spin.InitialValue, spin.FinalValue) = (-360, 0);
        (spin.DampingRatio, spin.Period) = ((float)Spin.Damping, TimeSpan.FromMilliseconds(Spin.PeriodMs));
        icon.StartAnimation("RotationAngleInDegrees", spin);
    }

    private void OnUse(object sender, RoutedEventArgs e) => Used?.Invoke(Result);
}
