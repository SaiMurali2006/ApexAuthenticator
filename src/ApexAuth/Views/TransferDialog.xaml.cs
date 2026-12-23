using Apex.Otp;
using Apex.UI;
using ApexAuth.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth.Views;

public sealed partial class TransferDialog : ContentDialog
{
    private IReadOnlyList<string> _codes = [];
    private int _page;

    public TransferDialog(IReadOnlyList<Account> accounts)
    {
        InitializeComponent();
        foreach (var account in accounts)
        {
            var name = account.Subtitle.Length > 0 ? $"{account.Title} ({account.Subtitle})" : account.Title;
            var choice = new CheckBox
            {
                Tag = account, IsChecked = true,
                Content = new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap }
            };
            choice.Click += (_, _) => IsPrimaryButtonEnabled = Chosen.Any();
            Choices.Children.Add(choice);
        }
    }

    private IEnumerable<Account> Chosen => Choices.Children.Cast<CheckBox>().Where(choice => choice.IsChecked == true).Select(choice => (Account)choice.Tag);

    private void OnNext(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (ChooseStep.Visibility == Visibility.Visible)
        {
            args.Cancel = true;
            _codes = GoogleMigration.Build(Chosen.ToList(), out var unsupported);
            ChooseStep.Visibility = Visibility.Collapsed;
            CloseButtonText = "";
            if (unsupported.Count > 0)
            {
                Unsupported.Text = "Left out because Google Authenticator can't use their settings: "
                                 + string.Join(", ", unsupported.Select(account => account.Title)) + ".";
                Unsupported.Visibility = Visibility.Visible;
            }
            ShowPage(0);
        }
        else if (_page < _codes.Count - 1)
        {
            args.Cancel = true;
            ShowPage(_page + 1);
        }
    }

    private void OnBack(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ShowPage(_page - 1);
    }

    private void ShowPage(int page)
    {
        _page = page;
        CodeStep.Visibility = ViewHelpers.Visible(_codes.Count > 0);
        NothingToShow.Visibility = ViewHelpers.Visible(_codes.Count == 0);
        PrimaryButtonText = page < _codes.Count - 1 ? "Next" : "Done";
        SecondaryButtonText = page > 0 ? "Back" : "";
        if (_codes.Count == 0) return;
        Progress.Text = _codes.Count == 1 ? "Scan this code" : $"Scan code {page + 1} of {_codes.Count}";
        Code.Show(_codes[page]);
    }

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        Code.Clear();
        _codes = [];
    }
}
