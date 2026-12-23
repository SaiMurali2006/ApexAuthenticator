using Apex.Otp;

namespace ApexAuth.Core;

public static class AccountSearch
{
    // Every word has to be somewhere in the names, in any order.
    public static bool Matches(Account account, string search) =>
        search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word =>
            account.Issuer.Contains(word, StringComparison.CurrentCultureIgnoreCase) || account.Name.Contains(word, StringComparison.CurrentCultureIgnoreCase));
}
