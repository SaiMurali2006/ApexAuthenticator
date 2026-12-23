using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth.Views;

public sealed partial class QrDialog : ContentDialog
{
    public QrDialog(Account account)
    {
        InitializeComponent();
        Title = account.Title;
        AccountName.Text = account.Subtitle;
        AccountName.Visibility = ViewHelpers.Visible(account.Subtitle.Length > 0);
        Code.Show(OtpAuthUri.Build(account));
    }

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args) => Code.Clear();
}
