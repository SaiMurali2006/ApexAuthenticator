using Apex.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Controls;

// A secret behind dots. The real value is in the tree only while it's shown, and never in an automation name.
public sealed class SecretText : Grid
{
    // Always the same number, so it doesn't tell how long the secret is.
    private const string Dots = "••••••••••";

    private readonly string _label;
    private readonly Func<string> _read;
    private readonly TextBlock _dots;
    private TextBlock? _value;

    public SecretText(string label, Func<string> read)
    {
        (_label, _read) = (label, read);
        _dots = Line(Dots, "hidden");
        Children.Add(_dots);
    }

    public async void Show(bool revealed)
    {
        AutomationProperties.SetAccessibilityView(_dots, revealed ? AccessibilityView.Raw : AccessibilityView.Content);
        if (revealed)
        {
            _value = Line(_read(), "shown");
            Children.Add(_value);
            Springs.Enter(_value);
            await Springs.ExitAsync(_dots, 0);
        }
        else if (_value is { } leaving)
        {
            _value = null;
            Springs.Enter(_dots, 0);
            await Springs.ExitAsync(leaving);
            Children.Remove(leaving);
        }
    }

    // Without a name of its own, a text block hands its text to every program that reads what is on screen.
    private TextBlock Line(string text, string state)
    {
        var line = new TextBlock { Text = text, Style = (Style)Application.Current.Resources["ApexCodeText"], TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetName(line, $"{_label}, {state}");
        return line;
    }
}
