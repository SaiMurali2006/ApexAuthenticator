using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Controls;

// The eye beside a hidden value.
public sealed class RevealButton : Button
{
    private readonly FontIcon _eye = new();
    private string _subject = "";
    private bool _isRevealed;

    public RevealButton()
    {
        Style = (Style)Application.Current.Resources["ApexIconButton"];
        _eye.FontSize = FontSize;
        Content = _eye;
        Click += (_, _) => IsRevealed = !IsRevealed;
        Show();
    }

    public event Action<bool>? Toggled;

    // What it shows, for its label: "password".
    public string Subject
    {
        get => _subject;
        set
        {
            _subject = value;
            Show();
        }
    }

    public bool IsRevealed
    {
        get => _isRevealed;
        set
        {
            if (value == _isRevealed) return;
            _isRevealed = value;
            Show();
            Toggled?.Invoke(value);
        }
    }

    private void Show()
    {
        _eye.Glyph = _isRevealed ? "\uED1A" : "\uE7B3";
        var label = $"{(_isRevealed ? "Hide" : "Show")} {_subject}";
        AutomationProperties.SetName(this, label);
        ToolTipService.SetToolTip(this, label);
    }
}
