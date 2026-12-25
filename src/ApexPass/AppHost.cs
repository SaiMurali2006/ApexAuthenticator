using Apex.Design;
using Apex.Shell;
using ApexPass.Core;
using ApexPass.Views;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass;

// What ApexPass adds to the shared shell: the list of entries, the generator, the check-up and importing.
public sealed class AppHost() : AppShell<Entry>(ApexPassApp.Identity, ApexPassApp.Mark, EntryVault.In(ApexPassApp.Identity.DataDirectory))
{
    protected override IHomeView CreateHome() => new HomeView(this);

    protected override IReadOnlyList<SettingsCard> SettingsCards =>
    [
        new("Import passwords", "Bring in a file that you exported from Chrome, Edge, Firefox or Bitwarden.", "Choose file", new ImportFlow(this, ShowHome).RunAsync, NeedsItems: false),
        new("Password check-up", "Finds weak, reused and old passwords. The check stays on this PC.", "Check passwords", CheckPasswordsAsync),
        new("Password generator", "Makes a strong password that you can use anywhere.", "Make a password", () => ShowDialogAsync(new GeneratorDialog(this)), NeedsItems: false)
    ];

    // Shows an entry, then the editor if the user asks for it. True when the entry was changed.
    public async Task<bool> OpenEntryAsync(Entry entry)
    {
        var details = new EntryDetailsDialog(this, entry);
        // Not only EditRequested: the result is None when the app locked meanwhile.
        return await ShowDialogAsync(details) == ContentDialogResult.Primary && await ShowDialogAsync(new EntryDialog(this, entry)) == ContentDialogResult.Primary;
    }

    // The clipboard clears itself after 30 seconds. False when it didn't work, after telling the user.
    public bool TryCopy(ReadOnlySpan<char> text)
    {
        if (Clipboard.Copy(text)) return true;
        Toast("Nothing was copied because another app is using the clipboard. Try again.", ToastKind.Error);
        return false;
    }

    public bool TryCopy(byte[] secret) => SecretChars.Read(secret, TryCopy);

    private async Task CheckPasswordsAsync()
    {
        var checkUp = new HealthDialog(this);
        await ShowDialogAsync(checkUp);
        if (checkUp.Chosen is { } id && Vault.Get(id) is { } entry) await OpenEntryAsync(entry);
    }
}
