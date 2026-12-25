using System.Globalization;
using System.Text;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Controls;

internal static class PrivateText
{
    private const char WordJoiner = '\u2060';

    // For showing a password that isn't made of words: it fills every line. Otherwise lines would end after each symbol.
    public static string FillLines(string password)
    {
        var text = new StringBuilder();
        for (int start = 0, length; start < password.Length; start += length)
        {
            length = StringInfo.GetNextTextElementLength(password, start);
            if (start > 0) text.Append(WordJoiner);
            text.Append(password, start, length);
        }
        return text.ToString();
    }

    // For a box in the editor or the details. The user may copy from it, but only through the app's own clipboard, which skips the history and clears itself.
    public static void KeepPrivate(this TextBox box, AppHost host)
    {
        box.IsSpellCheckEnabled = box.IsTextPredictionEnabled = false;
        box.CopyingToClipboard += (_, args) =>
        {
            args.Handled = true;
            Copy();
        };
        box.CuttingToClipboard += (_, args) =>
        {
            args.Handled = true;
            if (Copy()) box.SelectedText = "";
        };

        // WinUI ends a line with a carriage return only, which other apps show as one long line.
        bool Copy() => box.SelectionLength > 0 && host.TryCopy(box.SelectedText.ReplaceLineEndings());
    }
}
