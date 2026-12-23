using Apex.Vault;

namespace Apex.App.Tests;

// A vault in memory without any slow hashing. Its device signature is always { 7 }.
internal sealed class FakeVault : IVault
{
    public const string RightPassword = "marble-kite-lantern-42";
    public static readonly byte[] RightSignature = [7];

    public string Password { get; set; } = RightPassword;
    public Exception? Failure { get; set; }
    // Runs in the middle of every piece of work.
    public Action? During { get; set; }
    public List<string> OldCopies { get; } = [];
    public bool UpgradesOnUnlock { get; init; }

    public string VaultPath => "";
    public VaultState State { get; set; } = VaultState.Unlocked;
    public int Count => 1;
    public bool HasQuickUnlock { get; set; }
    public byte[] QuickUnlockChallenge => [1, 2, 3];
    public bool HasRecoveryPhrase { get; set; }

    public void Create(string password) => Work(() => (Password, State) = (password, VaultState.Unlocked));

    public void Unlock(string password) => Work(() =>
    {
        if (password != Password) throw new WrongPasswordException();
        State = VaultState.Unlocked;
        if (UpgradesOnUnlock) OldCopies.Add("data.v1.vault");
    });

    public bool VerifyPassword(string password) => Work(() => password == Password);
    public void ChangePassword(string current, string next) => Work(() =>
    {
        if (current != Password) throw new WrongPasswordException();
        (Password, HasQuickUnlock) = (next, false);
    });
    public void Lock() => State = VaultState.Locked;
    public void EnableQuickUnlock(byte[] challenge, byte[] signature) => Work(() => HasQuickUnlock = true);
    public void DisableQuickUnlock() => Work(() => HasQuickUnlock = false);
    public void UnlockWithSignature(byte[] signature) => Work(() =>
    {
        if (!signature.SequenceEqual(RightSignature)) throw new WrongPasswordException();
        State = VaultState.Unlocked;
    });
    public bool VerifySignature(byte[] signature) => Work(() => signature.SequenceEqual(RightSignature));
    public void SetRecoveryPhrase(RecoveryPhrase phrase) => Work(() => HasRecoveryPhrase = true);
    public void RemoveRecoveryPhrase() => Work(() => HasRecoveryPhrase = false);
    public bool VerifyRecoveryPhrase(RecoveryPhrase phrase) => Work(() => HasRecoveryPhrase);
    public void Recover(RecoveryPhrase phrase, string next) => Work(() => (Password, HasQuickUnlock, State) = (next, false, VaultState.Unlocked));
    public void ExportBackup(string path, string password) => Work(() => { });
    public bool BackupHasRecoveryPhrase(string path) => false;
    public ImportResult ImportBackup(string path, string password) => Work(() => password == Password ? new ImportResult(2, 0) : throw new WrongPasswordException());
    public ImportResult ImportBackup(string path, RecoveryPhrase phrase) => Work(() => new ImportResult(0, 1));
    public void SetAside() => State = VaultState.Missing;
    public IReadOnlyList<string> FindOldCopies() => [.. OldCopies];
    public void DeleteOldCopies() => OldCopies.Clear();
    public void Dispose() => Lock();

    private void Work(Action work) => Work(() => { work(); return true; });

    private T Work<T>(Func<T> work)
    {
        During?.Invoke();
        return Failure is null ? work() : throw Failure;
    }
}
