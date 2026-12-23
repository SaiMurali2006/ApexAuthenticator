using System.Security.Cryptography;
using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;
using ApexAuth.Core.Qr;
using ApexAuth.Core.Vault;
using ApexAuth.Platform;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace ApexAuth.Views;

internal enum AddSource { Screen, Image, Clipboard }

// Finds setup codes on screen, in an image or on the clipboard, shows what was found, and adds it once the user agrees.
internal sealed class AddFlow(AppHost host, Action changed)
{
    private const string LinkScheme = "otpauth://";
    // Time for the desktop to repaint without our window.
    private static readonly TimeSpan HideTime = TimeSpan.FromMilliseconds(250);

    public async Task RunAsync(AddSource source)
    {
        var seen = new HashSet<(int Batch, int Index)>();
        MigrationBatch? transfer = null;
        while (true)
        {
            var codes = await ReadAsync(source);
            // The app may have locked while the file picker was open or the screen was being read.
            if (codes is null || host.Vault.State != VaultState.Unlocked) return;

            var accounts = new List<Account>();
            var unsupported = 0;
            var unreadable = 0;
            string? problem = null;
            MigrationBatch? found = null;
            foreach (var code in codes)
            {
                string error;
                if (code.StartsWith(GoogleMigration.Scheme, StringComparison.OrdinalIgnoreCase))
                {
                    if (GoogleMigration.TryParse(code, out var batch, out error))
                    {
                        accounts.AddRange(batch.Accounts);
                        unsupported += batch.Unsupported;
                        found = batch;
                        seen.Add((batch.BatchId, batch.BatchIndex));
                        continue;
                    }
                }
                else if (OtpAuthUri.TryParse(code, out var account, out error))
                {
                    accounts.Add(account);
                    continue;
                }
                problem ??= error;
                // Other QR codes on the screen have nothing to do with us, but a broken setup code is worth a mention.
                if (code.StartsWith("otpauth", StringComparison.OrdinalIgnoreCase)) unreadable++;
            }

            if (accounts.Count == 0)
            {
                host.Toast(unsupported > 0 ? "ApexAuth can't read the type of code in this transfer." : problem ?? NothingFound(source), ToastKind.Error);
            }
            else
            {
                var result = default(ImportResult);
                try
                {
                    if (!await ConfirmAsync(accounts, unsupported + unreadable)) return;
                    if (!await host.TrySaveAsync(vault => result = vault.AddRange(accounts))) return;
                }
                finally
                {
                    // The vault keeps its own copies.
                    foreach (var account in accounts) CryptographicOperations.ZeroMemory(account.Secret);
                }
                changed();
                host.Toast(Describe(result), result.Added > 0 ? ToastKind.Success : ToastKind.Info);
            }

            transfer = found ?? transfer;
            if (transfer is null || transfer.BatchSize <= 1) return;
            var done = seen.Count(code => code.Batch == transfer.BatchId);
            if (done >= transfer.BatchSize) return;
            var next = await host.ConfirmAsync(
                $"{done} of {transfer.BatchSize} codes added",
                "This transfer has more codes. Show the next one, then continue.",
                source switch { AddSource.Screen => "Scan next", AddSource.Image => "Choose next", _ => "Paste next" }, false, "Stop here");
            if (!next) return;
        }
    }

    public static string Describe(ImportResult result) => (result.Added, result.Skipped) switch
    {
        (0, 0) => "There was nothing to add.",
        (0, 1) => "That account is already in your list.",
        (0, _) => "Those accounts are already in your list.",
        (1, 0) => "Account added.",
        (var added, 0) => $"{added} accounts added.",
        var (added, skipped) => $"{added} added, {skipped} already in your list."
    };

    private static string NothingFound(AddSource source) => source switch
    {
        AddSource.Screen => "No QR code found on your screen. Make it larger, keep all of it visible and try again.",
        AddSource.Image => "No QR code found in that image. Try a sharper or larger one.",
        _ => "There's no QR code or setup link on the clipboard. Copy one and try again."
    };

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
                var links = await LinksOnClipboardAsync();
                if (links.Count > 0) return links;
                var copied = await ScreenGrabber.FromClipboardAsync();
                return copied is null ? [] : await Task.Run(() => Decode(copied));
        }
    }

    // The picture may show a secret, so its pixels are wiped as soon as it's read.
    private static IReadOnlyList<string> Decode(PixelImage image)
    {
        try { return QrCodec.Decode(image); }
        finally { CryptographicOperations.ZeroMemory(image.Bgra); }
    }

    private static async Task<IReadOnlyList<string>> LinksOnClipboardAsync()
    {
        var content = Clipboard.GetContent();
        if (!content.Contains(StandardDataFormats.Text)) return [];
        var text = await content.GetTextAsync();
        return text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith(LinkScheme, StringComparison.OrdinalIgnoreCase)
                        || line.StartsWith(GoogleMigration.Scheme, StringComparison.OrdinalIgnoreCase))
            .Distinct().ToList();
    }

    private async Task<bool> ConfirmAsync(List<Account> accounts, int leftOut)
    {
        var resources = Application.Current.Resources;
        var list = new StackPanel { Spacing = 12 };
        foreach (var account in accounts)
        {
            var row = new StackPanel();
            row.Children.Add(Line(account.Title.Length > 0 ? account.Title : "Unnamed account", "ApexHeadingText"));
            if (account.Subtitle.Length > 0) row.Children.Add(Line(account.Subtitle, "ApexCaptionText"));
            list.Children.Add(row);
        }
        if (leftOut > 0)
            list.Children.Add(Line(leftOut == 1
                ? "1 more code couldn't be read. It will be left out."
                : $"{leftOut} more codes couldn't be read. They will be left out.", "ApexCaptionText"));

        var dialog = new ContentDialog
        {
            Style = (Style)resources["ApexDialog"],
            Title = accounts.Count == 1 ? "Add this account?" : $"Add these {accounts.Count} accounts?",
            Content = list,
            PrimaryButtonText = "Add",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        return await host.ShowDialogAsync(dialog) == ContentDialogResult.Primary;

        TextBlock Line(string text, string style) => new() { Text = text, Style = (Style)resources[style], TextWrapping = TextWrapping.Wrap };
    }
}
