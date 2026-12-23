using Apex.Otp;
using Apex.Shell;
using ApexAuth.Core;
using ApexAuth.Views;

namespace ApexAuth;

// What ApexAuth adds to the shared shell: the list of codes and moving accounts to a phone.
public sealed class AppHost() : AppShell<Account>(ApexAuthApp.Identity, ApexAuthApp.Mark, AccountVault.In(ApexAuthApp.Identity.DataDirectory))
{
    protected override IHomeView CreateHome() => new VaultView(this);

    protected override IReadOnlyList<SettingsCard> SettingsCards =>
        [new("Move to phone", "Copy accounts to Google Authenticator with QR codes.", "Choose accounts", MoveToPhoneAsync)];

    private async Task MoveToPhoneAsync()
    {
        if (!await ConfirmIdentityAsync("Move to phone", "The QR codes hold the secrets for your accounts. Enter your master password to show them.")) return;
        await ShowDialogAsync(new TransferDialog(Vault.Items));
    }
}
