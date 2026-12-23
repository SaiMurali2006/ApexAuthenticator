using System.Numerics;
using Apex.App;
using Apex.Design;
using Apex.UI;
using Apex.Vault;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;

namespace Apex.Shell;

public sealed partial class StrengthMeter : UserControl
{
    private static readonly Spring Filling = new(0.6, 50), Emptying = new(1, 25);

    private readonly Border[] _fills;
    private StrengthLevel _level;

    public StrengthMeter()
    {
        InitializeComponent();
        _fills = [.. Segments.Children.Select(track => (Border)((Border)track).Child)];
        foreach (var fill in _fills) ElementCompositionPreview.GetElementVisual(fill).Scale = new Vector3(0, 1, 1);
        ActualThemeChanged += (_, _) => Paint();
    }

    public void Update(StrengthResult result)
    {
        LevelRun.Text = UserText.Describe(result.Level);
        HintRun.Text = string.IsNullOrEmpty(result.Hint) ? "" : "  " + result.Hint;
        if (result.Level == _level) return;

        var before = (int)_level;
        _level = result.Level;
        Paint();
        for (var i = 0; i < _fills.Length; i++)
        {
            var filled = i < (int)_level;
            if (filled == i < before) continue;
            Fill(ElementCompositionPreview.GetElementVisual(_fills[i]), filled, Math.Abs(i - before));
        }
    }

    // Grows from the left edge, so CenterPoint stays at its default origin.
    private static void Fill(Visual visual, bool filled, int order)
    {
        var target = new Vector3(filled ? 1 : 0, 1, 1);
        if (Springs.Enabled) Springs.SpringScale(visual, target, filled ? Filling : Emptying, null, TimeSpan.FromMilliseconds(filled ? 40 * order : 0));
        else visual.Scale = target;
    }

    private void Paint()
    {
        var key = _level switch
        {
            StrengthLevel.TooShort or StrengthLevel.Weak => "ApexDangerBrush",
            StrengthLevel.Fair => "ApexWarningBrush",
            _ => "ApexSuccessBrush",
        };
        foreach (var fill in _fills) fill.Background = Tokens.Brush(key, ActualTheme);
    }
}
