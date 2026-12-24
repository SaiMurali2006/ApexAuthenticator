using Apex.App;
using Apex.Design;
using Apex.UI;
using Apex.Vault;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Apex.Shell;

// Shows a new recovery phrase, has the user type a few of its words back, and only then hands it to `save`,
// which returns a message when that failed.
public sealed partial class NewPhraseDialog : ContentDialog
{
    private const int Rows = RecoveryPhrase.WordCount / 2;

    private readonly RecoveryPhrase _phrase = RecoveryPhrase.Create();
    private readonly Func<RecoveryPhrase, Task<string?>> _save;

    public NewPhraseDialog(bool replacing, Func<RecoveryPhrase, Task<string?>> save)
    {
        InitializeComponent();
        _save = save;
        ReplaceNote.Visibility = ViewHelpers.Visible(replacing);
        for (var i = 0; i < Rows; i++) WordGrid.RowDefinitions.Add(new RowDefinition());
        for (var i = 0; i < RecoveryPhrase.WordCount; i++) AddWord(i);

        foreach (var index in PhraseCheck.PickWords())
        {
            var box = new TextBox
            {
                Header = $"Word {index + 1}", Tag = index, Style = (Style)Application.Current.Resources["ApexTextBox"]
            };
            box.KeepPrivate();
            Checks.Children.Add(box);
        }

        ShowStep(checking: false);
    }

    private void AddWord(int index)
    {
        var word = _phrase.Words[index];
        var number = new TextBlock { Text = $"{index + 1}", Style = (Style)WordGrid.Resources["Number"] };
        AutomationProperties.SetAccessibilityView(number, AccessibilityView.Raw);
        var text = new TextBlock { Text = word, Style = (Style)WordGrid.Resources["Word"] };
        AutomationProperties.SetName(text, $"Word {index + 1}: {word}");

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { number, text } };
        Grid.SetRow(row, index % Rows);
        Grid.SetColumn(row, index / Rows);
        WordGrid.Children.Add(row);
        Springs.Enter(row, Motion.WordRiseBy, delay: TimeSpan.FromMilliseconds(Motion.WordDelayMs + Motion.WordStaggerMs * index));
    }

    private void ShowStep(bool checking)
    {
        Title = checking ? "Check your words" : "Your recovery phrase";
        PrimaryButtonText = checking ? "Finish" : "Next";
        SecondaryButtonText = checking ? "Back" : "";
        WordsStep.Visibility = ViewHelpers.Visible(!checking);
        CheckStep.Visibility = ViewHelpers.Visible(checking);
        Error.SetMessage(null);
    }

    private void OnBack(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ShowStep(checking: false);
    }

    private async void OnNext(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (CheckStep.Visibility == Visibility.Collapsed)
        {
            args.Cancel = true;
            ShowStep(checking: true);
            Springs.Enter(CheckStep);
            Checks.Children[0].Focus(FocusState.Programmatic);
            return;
        }

        if (Checks.Children.Cast<TextBox>().FirstOrDefault(box => !PhraseCheck.Matches(_phrase, (int)box.Tag, box.Text)) is { } wrong)
        {
            args.Cancel = true;
            Fail($"Word {(int)wrong.Tag + 1} doesn't match. Check your paper, or go back to see the words.");
            wrong.SelectAll();
            wrong.Focus(FocusState.Programmatic);
            return;
        }

        var deferral = args.GetDeferral();
        try
        {
            IsPrimaryButtonEnabled = IsSecondaryButtonEnabled = false;
            if (await _save(_phrase) is not { } error) return;
            args.Cancel = true;
            Fail(error);
        }
        catch (Exception ex)
        {
            args.Cancel = true;
            Fail(UserText.Describe(ex));
        }
        finally
        {
            IsPrimaryButtonEnabled = IsSecondaryButtonEnabled = true;
            deferral.Complete();
        }
    }

    private void Fail(string message)
    {
        Error.SetMessage(message);
        Springs.Shake(Error);
    }

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        _phrase.Dispose();
        WordGrid.Children.Clear();
        foreach (var box in Checks.Children.Cast<TextBox>()) box.Text = "";
    }
}
