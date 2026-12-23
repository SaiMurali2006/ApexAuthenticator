using ApexAuth.Core.Vault;
using ApexAuth.Platform;

namespace ApexAuth.Views;

// Making and using a recovery phrase, shared by the lock screen and Settings.
internal static class PhraseFlow
{
    public static async Task OfferAsync(AppHost host)
    {
        if (await host.ConfirmAsync("Make a recovery phrase?",
            "It's 12 words that open your vault if you forget your master password. You can also make one later in Settings.",
            "Make one", false, "Not now")) await MakeAsync(host);
    }

    // The caller has confirmed who is asking.
    public static async Task MakeAsync(AppHost host)
    {
        await host.ShowDialogAsync(new NewPhraseDialog(host.Vault.HasRecoveryPhrase, async phrase =>
        {
            try
            {
                await host.RunVaultAsync(vault => vault.SetRecoveryPhrase(phrase));
            }
            catch (Exception ex) when (ex is not VaultLockedException)
            {
                return $"Your phrase wasn't saved. {AppHost.Describe(ex)}";
            }
            host.Toast("Your recovery phrase is ready.", ToastKind.Success);
            return null;
        }));
    }

    public static async Task RecoverAsync(AppHost host)
    {
        var hadHello = host.Vault.HasQuickUnlock;
        await host.ShowDialogAsync(new PhraseDialog("Forgot your password?", "Type the 12 words of your recovery phrase, in order.", "Next",
            phrase => host.AttemptAsync(vault =>
            {
                if (!vault.VerifyRecoveryPhrase(phrase)) throw new WrongRecoveryPhraseException();
            }),
            async (phrase, password) =>
            {
                var error = await host.AttemptAsync(vault => vault.Recover(phrase, password));
                if (error is not null) return error;
                host.ShowVault();
                host.Toast(hadHello ? "Password changed. Turn Windows Hello on again to keep using it." : "Password changed. Your 12 words still work.",
                    ToastKind.Success);
                if (hadHello) _ = WindowsHello.RemoveAsync();
                return null;
            }));
    }
}
