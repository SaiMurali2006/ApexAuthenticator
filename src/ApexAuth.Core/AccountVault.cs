using Apex.Otp;
using Apex.Vault;

namespace ApexAuth.Core;

// The encrypted list of accounts: Apex.Vault holding Apex.Otp accounts.
public static class AccountVault
{
    // Bound into every vault file and backup. Never change it.
    public const string App = "ApexAuth";

    public static Vault<Account> In(string directory) => new(App, directory, new AccountItems());

    // HOTP: increments and saves the counter, then returns the code for the new counter.
    public static string NextHotpCode(this Vault<Account> vault, Guid id)
    {
        if (vault.State != VaultState.Unlocked) throw new VaultLockedException();
        var account = vault.Items.FirstOrDefault(item => item.Id == id) ?? throw new KeyNotFoundException("That account no longer exists.");
        if (account.Type != OtpType.Hotp) throw new InvalidOperationException("Only counter-based accounts have a next code.");

        var next = new Account { Id = id };
        AccountItems.CopyFields(next, account);
        next.Counter = checked(account.Counter + 1);
        vault.Update(next);
        return OtpGenerator.Generate(account, DateTimeOffset.UtcNow);
    }
}
