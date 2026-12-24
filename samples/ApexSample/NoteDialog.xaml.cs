using System.Text;
using Apex.UI;
using Microsoft.UI.Xaml.Controls;

namespace ApexSample;

public sealed partial class NoteDialog : ContentDialog
{
    private readonly Note _note;

    public NoteDialog(Note note)
    {
        InitializeComponent();
        _note = note;
        TitleBox.Text = note.Title;
        TextBox.Text = Encoding.UTF8.GetString(note.Text);
    }

    private void OnSave(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = string.IsNullOrWhiteSpace(TitleBox.Text);
        if (args.Cancel) { Error.SetMessage("Give the note a title."); Springs.Shake(Error); return; }
        (_note.Title, _note.Text) = (TitleBox.Text.Trim(), Encoding.UTF8.GetBytes(TextBox.Text));
    }
}
