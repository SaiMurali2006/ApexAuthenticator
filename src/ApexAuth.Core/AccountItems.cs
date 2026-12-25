using Apex.Otp;
using Apex.Vault;
using ApexAuth.Core.Legacy;

namespace ApexAuth.Core;

internal sealed class AccountItems : VaultItems<Account>
{
    public override string ListName => "accounts";

    public override Guid IdOf(Account account) => account.Id;

    public override IEnumerable<byte[]> SecretsOf(Account account) => [account.Secret];

    public override Account Copy(Account account, Guid id)
    {
        var copy = new Account { Id = id };
        CopyFields(copy, account);
        copy.Secret = account.Secret.ToArray();
        return copy;
    }

    public override void Assign(Account target, Account source) => CopyFields(target, source);

    // Anything accepted here must also produce a code: an account that can't would lock the user out of all the others.
    public override void Validate(Account account)
    {
        if (account is not { Issuer: not null, Name: not null, Secret.Length: > 0, Counter: >= 0 }
            || account.Digits is < OtpGenerator.MinDigits or > OtpGenerator.MaxDigits
            || account.Period is < OtpGenerator.MinPeriod or > OtpGenerator.MaxPeriod
            || !Enum.IsDefined(account.Type)
            || !Enum.IsDefined(account.Algorithm))
        {
            throw new ArgumentException("The account has missing or unsupported settings.");
        }
    }

    // The names don't count: the same secret with another label is still the same account.
    public override bool AreSame(Account a, Account b) =>
        a.Type == b.Type && a.Algorithm == b.Algorithm && a.Digits == b.Digits && a.Period == b.Period
        && a.Secret.AsSpan().SequenceEqual(b.Secret);

    public override int HashOf(Account account)
    {
        var hash = new HashCode();
        hash.Add((account.Type, account.Algorithm, account.Digits, account.Period));
        hash.AddBytes(account.Secret);
        return hash.ToHashCode();
    }

    public override IReadOnlyList<Account> OpenVersion1(byte[] file, string password) => LegacyVault.Open(file, password);

    internal static void CopyFields(Account target, Account source)
    {
        target.Issuer = source.Issuer;
        target.Name = source.Name;
        target.Secret = source.Secret;
        target.Type = source.Type;
        target.Algorithm = source.Algorithm;
        target.Digits = source.Digits;
        target.Period = source.Period;
        target.Counter = source.Counter;
        target.CreatedUtc = source.CreatedUtc;
    }
}
