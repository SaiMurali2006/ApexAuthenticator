using System.Text.Json.Nodes;
using ApexAuth.Core.Models;
using ApexAuth.Core.Vault;

namespace ApexAuth.Core.Tests.Vault;

public abstract class VaultTestBase : IDisposable
{
    protected const string Password = "correct horse battery";
    protected const string OtherPassword = "another long password";
    internal static readonly KdfCost FastCost = new(64, 1);

    private readonly List<VaultService> _services = [];

    protected string Dir { get; } = Directory.CreateTempSubdirectory("apexauth-test-").FullName;
    protected string VaultPath => Path.Combine(Dir, "data.vault");
    protected byte[] DiskBytes => File.ReadAllBytes(VaultPath);

    protected VaultService NewService(string? directory = null)
    {
        var service = new VaultService(directory ?? Dir, FastCost);
        _services.Add(service);
        return service;
    }

    protected VaultService NewVault(params Account[] accounts)
    {
        var service = NewService();
        service.Create(Password);
        service.AddRange(accounts);
        return service;
    }

    protected VaultService Reopen(string password = Password)
    {
        var service = NewService();
        service.Unlock(password);
        return service;
    }

    protected static Account Totp(string issuer, byte seed, string name = "user") => new()
    {
        Issuer = issuer,
        Name = name,
        Secret = Enumerable.Range(0, 20).Select(i => (byte)(seed + i)).ToArray(),
        CreatedUtc = new DateTime(2026, 5, 25, 12, 0, 0, DateTimeKind.Utc)
    };

    protected static Account Hotp(string issuer, byte seed, long counter = 0)
    {
        var account = Totp(issuer, seed);
        account.Type = OtpType.Hotp;
        account.Counter = counter;
        return account;
    }

    // Every field, secrets included, in one comparable value.
    protected static string Describe(IEnumerable<Account> accounts) => string.Join('\n', accounts.Select(a =>
        $"{a.Id}|{a.Issuer}|{a.Name}|{Convert.ToHexString(a.Secret)}|{a.Type}|{a.Algorithm}|{a.Digits}|{a.Period}|{a.Counter}|{a.CreatedUtc:O}"));

    protected static JsonObject ParseJson(byte[] bytes) => JsonNode.Parse(bytes)!.AsObject();

    protected void WriteJson(JsonNode json) => File.WriteAllText(VaultPath, json.ToJsonString());

    // Keeps the vault readable but makes replacing it fail, as an antivirus scan or a sync client can.
    protected FileStream BlockReplace() => new(VaultPath, FileMode.Open, FileAccess.Read, FileShare.Read);

    public void Dispose()
    {
        foreach (var service in _services) service.Dispose();
        Directory.Delete(Dir, recursive: true);
        GC.SuppressFinalize(this);
    }
}
