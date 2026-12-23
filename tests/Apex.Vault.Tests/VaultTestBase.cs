using System.Text.Json.Nodes;
using Apex.Tests;

namespace Apex.Vault.Tests;

public abstract class VaultTestBase : IDisposable
{
    protected const string App = "TestApp";
    protected const string Password = "correct horse battery";
    protected const string OtherPassword = "another long password";
    internal static readonly KdfCost FastCost = new(64, 1);
    internal static readonly VaultFormat<Entry> Format = new(App, new EntryItems());

    private readonly List<Vault<Entry>> _services = [];

    protected string Dir { get; } = Directory.CreateTempSubdirectory("apex-vault-test-").FullName;
    protected string VaultPath => Path.Combine(Dir, "data.vault");
    protected byte[] DiskBytes => File.ReadAllBytes(VaultPath);

    protected Vault<Entry> NewService(string? directory = null)
    {
        var service = new Vault<Entry>(App, directory ?? Dir, new EntryItems(), FastCost);
        _services.Add(service);
        return service;
    }

    protected Vault<Entry> NewVault(params Entry[] accounts)
    {
        var service = NewService();
        service.Create(Password);
        service.AddRange(accounts);
        return service;
    }

    protected Vault<Entry> Reopen(string password = Password)
    {
        var service = NewService();
        service.Unlock(password);
        return service;
    }

    protected static Entry Item(string title, byte seed, long rank = 0) => new()
    {
        Title = title,
        Secret = Enumerable.Range(0, 20).Select(i => (byte)(seed + i)).ToArray(),
        Rank = rank,
        CreatedUtc = new DateTime(2026, 5, 25, 12, 0, 0, DateTimeKind.Utc)
    };

    // Every field, secrets included, in one comparable value.
    protected static string Describe(IEnumerable<Entry> items) => string.Join('\n', items.Select(x =>
        $"{x.Id}|{x.Title}|{x.Note}|{Convert.ToHexString(x.Secret)}|{x.Kind}|{x.Rank}|{x.CreatedUtc:O}"));

    protected static JsonObject ParseJson(byte[] bytes) => JsonNode.Parse(bytes)!.AsObject();

    protected void WriteJson(JsonNode json) => File.WriteAllText(VaultPath, json.ToJsonString());

    protected IDisposable BlockReplace() => Blocked.Replace(VaultPath);

    public void Dispose()
    {
        foreach (var service in _services) service.Dispose();
        Directory.Delete(Dir, recursive: true);
        GC.SuppressFinalize(this);
    }
}
