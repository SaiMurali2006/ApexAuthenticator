using ApexAuth.Core.Models;

namespace ApexAuth.Core.Vault;

// Not thread-safe: callers run one operation at a time. Methods marked slow run a KDF; call them off the UI thread.
public sealed class VaultService(string directory) : IDisposable
{
    public const int MinPasswordLength = 10;

    public string VaultPath { get; } = Path.Combine(directory, "data.vault");
    public VaultState State => throw new NotImplementedException();
    public IReadOnlyList<Account> Accounts => throw new NotImplementedException();

    // Slow.
    public void Create(string password) => throw new NotImplementedException();
    // Slow. Opens v2 vaults and legacy v1 vaults; a v1 vault is upgraded to v2 in place after its original is copied to data.v1.vault.
    public void Unlock(string password) => throw new NotImplementedException();
    // Slow.
    public bool VerifyPassword(string password) => throw new NotImplementedException();
    // Slow. Rotates the data key, so it also removes quick unlock.
    public void ChangePassword(string current, string next) => throw new NotImplementedException();
    // Wipes every account secret and key from memory.
    public void Lock() => throw new NotImplementedException();

    // Every mutation saves atomically before returning; if the save throws, the in-memory list is unchanged.
    // Add/AddRange skip accounts already present (same type, secret, algorithm, digits, period).
    public ImportResult AddRange(IEnumerable<Account> accounts) => throw new NotImplementedException();
    public void Update(Account account) => throw new NotImplementedException();
    public void Remove(Guid id) => throw new NotImplementedException();
    public void Move(Guid id, int newIndex) => throw new NotImplementedException();
    // HOTP: increments and persists the counter, then returns the code for the new counter.
    public string NextHotpCode(Guid id) => throw new NotImplementedException();

    // Quick unlock: a second key slot wrapped by HKDF(signature) where signature = Windows Hello signing QuickUnlockChallenge.
    public bool HasQuickUnlock => throw new NotImplementedException();
    public byte[] QuickUnlockChallenge => throw new NotImplementedException();
    public static byte[] NewQuickUnlockChallenge() => throw new NotImplementedException();
    public void EnableQuickUnlock(byte[] challenge, byte[] signature) => throw new NotImplementedException();
    public void DisableQuickUnlock() => throw new NotImplementedException();
    public void UnlockWithSignature(byte[] signature) => throw new NotImplementedException();

    // Slow. Backups are v2 files with a password slot only; import also reads legacy v1 backups.
    public void ExportBackup(string path, string password) => throw new NotImplementedException();
    public ImportResult ImportBackup(string path, string password) => throw new NotImplementedException();

    public void Dispose() => throw new NotImplementedException();
}
