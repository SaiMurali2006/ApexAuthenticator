using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Controls;

internal static class PrivateText
{
    // For a box that holds a secret. The user may copy from it, but only through the app's own clipboard, which skips the history and clears itself.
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
