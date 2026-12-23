using System.Globalization;
using System.Security.Cryptography;
using Apex.Otp;

namespace ApexAuth.Core;

// What someone typed to add or rename an account. Without any error there is an Account, whose secret the caller zeroes.
public sealed class AccountForm
{
    private const string BadKey = "Check the key. It only uses the letters A to Z and the digits 2 to 7.";

    public string? NameError { get; private init; }
    public string? KeyError { get; private init; }
    // About the period or the counter.
    public string? OptionsError { get; private init; }
    public Account? Account { get; private init; }

    // For a hint while typing. An empty key isn't wrong yet.
    public static string? FindKeyProblem(string key)
    {
        var valid = Base32.TryDecode(key, out var secret);
        CryptographicOperations.ZeroMemory(secret);
        return valid || key.Length == 0 ? null : BadKey;
    }

    public static AccountForm ReadNew(string service, string name, string key, OtpType type, OtpHash algorithm, int digits, string period, string counter)
    {
        var validKey = Base32.TryDecode(key, out var secret);
        var (seconds, count) = (new Account().Period, 0L);
        var form = new AccountForm
        {
            NameError = FindNameProblem(service, name),
            KeyError = validKey ? null : key.Trim().Length == 0 ? "Enter the setup key from the service." : BadKey,
            OptionsError = type == OtpType.Hotp
                ? long.TryParse(counter, NumberStyles.None, CultureInfo.InvariantCulture, out count) ? null : "The counter must be a whole number."
                : int.TryParse(period, NumberStyles.None, CultureInfo.InvariantCulture, out seconds) && seconds is >= OtpGenerator.MinPeriod and <= OtpGenerator.MaxPeriod
                    ? null : $"The period must be {OtpGenerator.MinPeriod} to {OtpGenerator.MaxPeriod} seconds."
        };
        if (form is not { NameError: null, KeyError: null, OptionsError: null })
        {
            CryptographicOperations.ZeroMemory(secret);
            return form;
        }

        return new AccountForm
        {
            Account = new Account
            {
                Issuer = service.Trim(), Name = name.Trim(), Secret = secret, Type = type, Algorithm = algorithm, Digits = digits, Period = seconds, Counter = count
            }
        };
    }

    // The result is a copy, so the list keeps its old names if saving fails.
    public static AccountForm Rename(Account account, string service, string name)
    {
        if (FindNameProblem(service, name) is { } problem) return new AccountForm { NameError = problem };
        var renamed = new Account { Id = account.Id };
        AccountItems.CopyFields(renamed, account);
        (renamed.Issuer, renamed.Name, renamed.Secret) = (service.Trim(), name.Trim(), account.Secret.ToArray());
        return new AccountForm { Account = renamed };
    }

    private static string? FindNameProblem(string service, string name) =>
        string.IsNullOrWhiteSpace(service) && string.IsNullOrWhiteSpace(name) ? "Enter a service or account name." : null;
}
