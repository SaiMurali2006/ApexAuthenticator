using System.Security.Cryptography;
using Apex.Design;
using Apex.Otp;
using Apex.Platform;
using Apex.Qr;
using Apex.Vault;
using ApexAuth.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace ApexAuth.Views;

// Finds setup codes on screen, in an image or on the clipboard, shows what was found, and adds it once the user agrees.
internal sealed class AddFlow(AppHost host, Action changed)
{
    // Time for the desktop to repaint without our window.
    private static readonly TimeSpan HideTime = TimeSpan.FromMilliseconds(250);

    public async Task RunAsync(AddSource source)
    {
        var scan = new SetupScan();
        while (true)
        {
            var codes = await ReadAsync(source);
            // The app may have locked while the file picker was open or the screen was being read.
            if (codes is null || host.Vault.State != VaultState.Unlocked) return;

            var round = scan.Read(codes, source);
            if (round.Problem is not null) host.Toast(round.Problem, ToastKind.Error);
            else if (!await AddAsync(round)) return;

            if (scan.Unfinished is not var (done, total)) return;
            var next = await host.ConfirmAsync($"{done} of {total} codes added", "This transfer has more codes. Show the next one, then continue.",
                source switch { AddSource.Screen => "Scan next", AddSource.Image => "Choose next", _ => "Paste next" }, false, "Stop here");
            if (!next) return;
        }
    }

    private async Task<bool> AddAsync(SetupRound round)
    {
        var result = default(ImportResult);
        try
        {
            if (!await ConfirmAsync(round) || !await host.TrySaveAsync(vault => result = vault.AddRange(round.Accounts))) return false;
        }
        finally
        {
            // The vault keeps its own copies.
            foreach (var account in round.Accounts) CryptographicOperations.ZeroMemory(account.Secret);
        }
        changed();
        host.ToastAdded(result);
        return true;
    }

    // Null when the user cancelled.
    private async Task<IReadOnlyList<string>?> ReadAsync(AddSource source)
    {
        switch (source)
        {
            case AddSource.Screen:
                NativeWindow.Hide(host.Window);
                try
                {
                    await Task.Delay(HideTime);
                    return await Task.Run(() => ScreenGrabber.CaptureMonitors().SelectMany(Decode).Distinct().ToList());
                }
                finally
                {
                    if (host.Vault.State == VaultState.Unlocked) NativeWindow.ShowAndFocus(host.Window);
                }
            case AddSource.Image:
                var path = await FileDialogs.OpenAsync(host.Hwnd, ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp");
                if (path is null) return null;
                var image = await ScreenGrabber.LoadFileAsync(path);
                return image is null ? [] : await Task.Run(() => Decode(image));
            default:
                var content = Clipboard.GetContent();
                if (content.Contains(StandardDataFormats.Text) && SetupScan.LinksIn(await content.GetTextAsync()) is { Count: > 0 } links) return links;
                var copied = await ScreenGrabber.FromClipboardAsync();
                return copied is null ? [] : await Task.Run(() => Decode(copied));
        }
    }

    // The picture may show a secret, so its pixels are wiped as soon as it's read.
    private static IReadOnlyList<string> Decode(PixelImage image)
    {
        try { return QrCodec.Decode(image.Bgra, image.Width, image.Height); }
        finally { CryptographicOperations.ZeroMemory(image.Bgra); }
    }

    private async Task<bool> ConfirmAsync(SetupRound round)
    {
        var resources = Application.Current.Resources;
        var list = new StackPanel { Spacing = 12 };
        foreach (var account in round.Accounts)
        {
            var row = new StackPanel();
            row.Children.Add(Line(account.Title.Length > 0 ? account.Title : "Unnamed account", "ApexHeadingText"));
            if (account.Subtitle.Length > 0) row.Children.Add(Line(account.Subtitle, "ApexCaptionText"));
            list.Children.Add(row);
        }
        if (round.LeftOut > 0)
            list.Children.Add(Line(round.LeftOut == 1
                ? "1 more code couldn't be read. It will be left out."
                : $"{round.LeftOut} more codes couldn't be read. They will be left out.", "ApexCaptionText"));

        var dialog = new ContentDialog
        {
            Style = (Style)resources["ApexDialog"],
            Title = round.Accounts.Count == 1 ? "Add this account?" : $"Add these {round.Accounts.Count} accounts?",
            Content = list,
            PrimaryButtonText = "Add",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        return await host.ShowDialogAsync(dialog) == ContentDialogResult.Primary;

        TextBlock Line(string text, string style) => new() { Text = text, Style = (Style)resources[style], TextWrapping = TextWrapping.Wrap };
    }
}
