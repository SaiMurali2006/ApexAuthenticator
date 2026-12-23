using Apex.UI;
using Apex.Vault;

namespace Apex.Shell;

// Making and using a recovery phrase, shared by the lock screen and Settings.
internal static class PhraseFlow
{
    public static async Task OfferAsync(AppShell shell)
    {
        if (await shell.ConfirmAsync("Make a recovery phrase?",
            "It's 12 words that open your vault if you forget your master password. You can also make one later in Settings.",
            "Make one", false, "Not now")) await MakeAsync(shell);
    }

    // The caller has confirmed who is asking.
    public static async Task MakeAsync(AppShell shell) => await shell.ShowDialogAsync(new NewPhraseDialog(shell.Vault.HasRecoveryPhrase, shell.SavePhraseAsync));

    public static async Task RecoverAsync(AppShell shell) =>
        await shell.ShowDialogAsync(new PhraseDialog("Forgot your password?", "Type the 12 words of your recovery phrase, in order.", "Next", shell.CheckPhraseAsync, shell.RecoverAsync));
}
