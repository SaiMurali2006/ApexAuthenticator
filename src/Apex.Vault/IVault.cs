namespace Apex.Vault;

public enum VaultState { Missing, Locked, Unlocked }

public readonly record struct ImportResult(int Added, int Skipped);

// What the shared screens may do with a vault, whatever the app keeps in it. The items themselves are on Vault<T>.
// Not thread-safe: callers run one operation at a time. Methods marked slow run a KDF; call them off the UI thread.
public interface IVault : IDisposable
{
    const int MinPasswordLength = 10;

    string VaultPath { get; }
    VaultState State { get; }
    // 0 while locked.
    int Count { get; }

    // Slow.
    void Create(string password);

    // Slow. A version 1 file is upgraded in place after its original is copied to data.v1.vault.
    void Unlock(string password);

    // Slow.
    bool VerifyPassword(string password);

    // Slow. Rotates the data key, so it also removes quick unlock. The recovery phrase keeps working.
    void ChangePassword(string current, string next);

    // Wipes every secret and key from memory.
    void Lock();

    // Quick unlock: a second key slot wrapped by HKDF(signature) where signature = Windows Hello signing QuickUnlockChallenge.
    // False for a file that can't be read; unlocking with the password reports why.
    bool HasQuickUnlock { get; }
    byte[] QuickUnlockChallenge { get; }
    void EnableQuickUnlock(byte[] challenge, byte[] signature);
    void DisableQuickUnlock();
    void UnlockWithSignature(byte[] signature);

    // Whether the signature opens the quick unlock slot of the unlocked vault.
    bool VerifySignature(byte[] signature);

    // Recovery phrase: a third key slot that opens with the phrase. The vault keeps only a public key made from it.
    bool HasRecoveryPhrase { get; }

    // Makes or replaces it. Backups keep opening with the phrase they were exported with.
    void SetRecoveryPhrase(RecoveryPhrase phrase);
    void RemoveRecoveryPhrase();

    // Whether the phrase opens the vault on disk, which stays locked.
    bool VerifyRecoveryPhrase(RecoveryPhrase phrase);

    // Slow. Unlocks with the phrase and replaces the forgotten password. Rotates the data key, so it also removes quick unlock.
    void Recover(RecoveryPhrase phrase, string next);

    // Slow. Backups have a password slot and the vault's recovery phrase, if any.
    void ExportBackup(string path, string password);
    bool BackupHasRecoveryPhrase(string path);

    // Slow. Also reads version 1 backups.
    ImportResult ImportBackup(string path, string password);
    ImportResult ImportBackup(string path, RecoveryPhrase phrase);

    // Makes room for a new vault when this one can't be opened. The file is renamed, never deleted.
    void SetAside();

    // Pre-upgrade copies in the vault folder. They still open with the password that was in use when they were made.
    IReadOnlyList<string> FindOldCopies();
    void DeleteOldCopies();
}
