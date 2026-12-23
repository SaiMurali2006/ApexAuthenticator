using System.Security.Cryptography;
using ApexAuth.Core.Legacy;
using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;
using ApexAuth.Core.Security;
using NSec.Cryptography;

namespace ApexAuth.Core.Vault;

// Not thread-safe: callers run one operation at a time. Methods marked slow run a KDF; call them off the UI thread.
public sealed class VaultService : IDisposable
{
    public const int MinPasswordLength = 10;

    private readonly string _directory;
    private readonly KdfCost _cost;
    private VaultSession? _session;

    public VaultService(string directory) : this(directory, KdfCost.Default)
    {
    }

    internal VaultService(string directory, KdfCost cost)
    {
        _directory = directory;
        _cost = cost;
        VaultPath = Path.Combine(directory, "data.vault");
    }

    public string VaultPath { get; }
    public VaultState State => _session is not null ? VaultState.Unlocked : File.Exists(VaultPath) ? VaultState.Locked : VaultState.Missing;
    // Empty while locked. The accounts are live objects; change them through Update.
    public IReadOnlyList<Account> Accounts => _session?.Accounts ?? (IReadOnlyList<Account>)[];

    private VaultSession Session => _session ?? throw new VaultLockedException();

    // Slow.
    public void Create(string password)
    {
        CheckNewPassword(password);
        if (State != VaultState.Missing) throw new InvalidOperationException("A vault already exists.");

        Directory.CreateDirectory(_directory);
        var file = NewFile(password, [], null, out var dataKey);
        try
        {
            AtomicFile.Write(VaultPath, file.Serialize(), overwrite: false);
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }

        _session = new VaultSession(dataKey, file, []);
    }

    // Slow. Also opens legacy v1 vaults; one is upgraded in place after its original is copied to data.v1.vault.
    public void Unlock(string password)
    {
        var bytes = VaultFile.Read(VaultPath);
        var session = VaultFile.ReadVersion(bytes) == LegacyVault.Version ? Upgrade(bytes, password) : Open(bytes, password);
        Lock();
        _session = session;
    }

    // Slow.
    public bool VerifyPassword(string password)
    {
        try
        {
            if (_session is not null)
            {
                VaultCrypto.Unwrap(_session.File.Slots.Password, password).Dispose();
                return true;
            }

            var bytes = VaultFile.Read(VaultPath);
            if (VaultFile.ReadVersion(bytes) == LegacyVault.Version)
                Zero(LegacyVault.Open(bytes, password));
            else
                VaultCrypto.Unwrap(VaultFile.Parse(bytes).Slots.Password, password).Dispose();
            return true;
        }
        catch (WrongPasswordException)
        {
            return false;
        }
    }

    // Slow. Rotates the data key, so it also removes quick unlock. The recovery phrase keeps working.
    public void ChangePassword(string current, string next)
    {
        var session = Session;
        CheckNewPassword(next);
        VaultCrypto.Unwrap(session.File.Slots.Password, current).Dispose();
        SetPassword(session, next);
    }

    // Wipes every account secret and key from memory.
    public void Lock()
    {
        _session?.Dispose();
        _session = null;
    }

    // Every mutation saves atomically before returning; if the save throws, the in-memory list is unchanged.
    // Add/AddRange skip accounts already present (same type, secret, algorithm, digits, period).
    public ImportResult AddRange(IEnumerable<Account> accounts)
    {
        var session = Session;
        var all = session.Accounts.ToList();
        var ids = all.Select(account => account.Id).ToHashSet();
        var added = new List<Account>();
        var skipped = 0;

        try
        {
            foreach (var account in accounts)
            {
                PayloadCodec.Validate(account);
                if (all.Exists(existing => IsSameCredential(existing, account)))
                {
                    skipped++;
                    continue;
                }

                var copy = Copy(account);
                while (copy.Id == Guid.Empty || !ids.Add(copy.Id)) copy.Id = Guid.NewGuid();
                added.Add(copy);
                all.Add(copy);
            }

            if (added.Count > 0) Save(session, session.File.Slots, all);
        }
        catch
        {
            Zero(added);
            throw;
        }

        return new ImportResult(added.Count, skipped);
    }

    public void Update(Account account)
    {
        var session = Session;
        var live = Find(session, account.Id);
        var copy = Copy(account);
        VaultFile file;
        try
        {
            file = Write(session, session.File.Slots, session.Accounts.Select(x => ReferenceEquals(x, live) ? copy : x).ToList());
        }
        catch
        {
            Zero([copy]);
            // The caller may have edited the live object itself, so put back what was last saved.
            if (ReferenceEquals(account, live)) Revert(session, live);
            throw;
        }

        Assign(live, copy);
        session.Adopt(session.DataKey, file, session.Accounts);
    }

    public void Remove(Guid id)
    {
        var session = Session;
        var account = Find(session, id);
        Save(session, session.File.Slots, session.Accounts.Where(x => !ReferenceEquals(x, account)).ToList());
    }

    public void Move(Guid id, int newIndex)
    {
        var session = Session;
        var account = Find(session, id);
        ArgumentOutOfRangeException.ThrowIfNegative(newIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(newIndex, session.Accounts.Count);
        if (ReferenceEquals(session.Accounts[newIndex], account)) return;

        var all = session.Accounts.ToList();
        all.Remove(account);
        all.Insert(newIndex, account);
        Save(session, session.File.Slots, all);
    }

    // HOTP: increments and persists the counter, then returns the code for the new counter.
    public string NextHotpCode(Guid id) => OtpGenerator.Generate(AdvanceCounter(id), DateTimeOffset.UtcNow);

    internal Account AdvanceCounter(Guid id)
    {
        var session = Session;
        var account = Find(session, id);
        if (account.Type != OtpType.Hotp) throw new InvalidOperationException("Only counter-based accounts have a next code.");

        var previous = account.Counter;
        account.Counter = checked(previous + 1);
        try
        {
            Save(session, session.File.Slots, session.Accounts);
        }
        catch
        {
            account.Counter = previous;
            throw;
        }

        return account;
    }

    // Quick unlock: a second key slot wrapped by HKDF(signature) where signature = Windows Hello signing QuickUnlockChallenge.
    // False for a file that can't be read; unlocking with the password reports why.
    public bool HasQuickUnlock => HasSlot(() => ReadSlots()?.Hello);

    public byte[] QuickUnlockChallenge => (ReadSlots()?.Hello ?? throw NoQuickUnlock()).Challenge.ToArray();

    public static byte[] NewQuickUnlockChallenge() => RandomNumberGenerator.GetBytes(VaultCrypto.ChallengeSize);

    public void EnableQuickUnlock(byte[] challenge, byte[] signature)
    {
        var session = Session;
        if (challenge.Length != VaultCrypto.ChallengeSize) throw new ArgumentException("The challenge must come from NewQuickUnlockChallenge.");
        // A short signature would make this slot the weakest way into the vault.
        if (signature.Length < VaultCrypto.KeySize) throw new ArgumentException("The signature is too short.");

        var hello = VaultCrypto.WrapWithSignature(session.DataKey, challenge, signature);
        Save(session, session.File.Slots with { Hello = hello }, session.Accounts);
    }

    public void DisableQuickUnlock()
    {
        var session = Session;
        if (session.File.Slots.Hello is null) return;
        Save(session, session.File.Slots with { Hello = null }, session.Accounts);
    }

    public void UnlockWithSignature(byte[] signature)
    {
        var bytes = VaultFile.Read(VaultPath);
        if (VaultFile.ReadVersion(bytes) == LegacyVault.Version) throw NoQuickUnlock();
        var file = VaultFile.Parse(bytes);
        var session = Open(file, VaultCrypto.Unwrap(file.Slots.Hello ?? throw NoQuickUnlock(), signature));
        Lock();
        _session = session;
    }

    // Whether the signature opens the quick unlock slot of the unlocked vault.
    public bool VerifySignature(byte[] signature)
    {
        try
        {
            VaultCrypto.Unwrap(Session.File.Slots.Hello ?? throw NoQuickUnlock(), signature).Dispose();
            return true;
        }
        catch (WrongPasswordException)
        {
            return false;
        }
    }

    // Recovery phrase: a third key slot that opens with the phrase. The vault keeps only a public key made from it.
    public bool HasRecoveryPhrase => HasSlot(() => ReadSlots()?.Recovery);

    public static bool BackupHasRecoveryPhrase(string path) => HasSlot(() => ReadSlots(path)?.Recovery);

    // Makes or replaces it. Backups keep opening with the phrase they were exported with.
    public void SetRecoveryPhrase(RecoveryPhrase phrase)
    {
        var session = Session;
        var recovery = VaultCrypto.WrapForRecovery(session.DataKey, VaultCrypto.RecoveryPublicKey(phrase));
        Save(session, session.File.Slots with { Recovery = recovery }, session.Accounts);
    }

    public void RemoveRecoveryPhrase()
    {
        var session = Session;
        if (session.File.Slots.Recovery is null) return;
        Save(session, session.File.Slots with { Recovery = null }, session.Accounts);
    }

    // Whether the phrase opens the vault on disk, which stays locked.
    public bool VerifyRecoveryPhrase(RecoveryPhrase phrase)
    {
        try
        {
            Open(VaultFile.Read(VaultPath), phrase).Dispose();
            return true;
        }
        catch (WrongRecoveryPhraseException)
        {
            return false;
        }
    }

    // Slow. Unlocks with the phrase and replaces the forgotten password. Rotates the data key, so it also removes quick unlock.
    public void Recover(RecoveryPhrase phrase, string next)
    {
        CheckNewPassword(next);
        var session = Open(VaultFile.Read(VaultPath), phrase);
        try
        {
            SetPassword(session, next);
        }
        catch
        {
            session.Dispose();
            throw;
        }

        Lock();
        _session = session;
    }

    // Slow. Backups have a password slot and the vault's recovery phrase, if any; import also reads legacy v1 backups.
    public void ExportBackup(string path, string password)
    {
        var session = Session;
        CheckNewPassword(password);
        if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(VaultPath), StringComparison.OrdinalIgnoreCase))
            throw new IOException("That file is your vault. Choose another name for the backup.");

        var file = NewFile(password, session.Accounts, session.File.Slots.Recovery?.PublicKey, out var dataKey);
        dataKey.Dispose();
        AtomicFile.Write(path, file.Serialize(), overwrite: true);
    }

    public ImportResult ImportBackup(string path, RecoveryPhrase phrase)
    {
        _ = Session;
        using var backup = Open(VaultFile.Read(path), phrase);
        return AddRange(backup.Accounts);
    }

    // Slow.
    public ImportResult ImportBackup(string path, string password)
    {
        _ = Session;
        var bytes = VaultFile.Read(path);
        if (VaultFile.ReadVersion(bytes) == LegacyVault.Version)
        {
            var accounts = LegacyVault.Open(bytes, password);
            try
            {
                return AddRange(accounts);
            }
            finally
            {
                Zero(accounts);
            }
        }

        using var backup = Open(bytes, password);
        return AddRange(backup.Accounts);
    }

    public void Dispose() => Lock();

    // Makes room for a new vault when this one can't be opened. The file is renamed, never deleted.
    public void SetAside()
    {
        if (State != VaultState.Locked) throw new InvalidOperationException("Only a locked vault can be set aside.");
        File.Move(VaultPath, FreePath("data.damaged"));
    }

    // Pre-upgrade copies in the vault folder. They still open with the password that was in use when they were made.
    public IReadOnlyList<string> FindOldCopies() =>
        Directory.Exists(_directory)
            ? [.. Directory.EnumerateFiles(_directory, "data.v1*.vault"), .. Directory.EnumerateFiles(_directory, "data.vault.bak")]
            : [];

    public void DeleteOldCopies()
    {
        foreach (var path in FindOldCopies()) File.Delete(path);
    }

    private static VaultSession Open(byte[] bytes, string password)
    {
        var file = VaultFile.Parse(bytes);
        return Open(file, VaultCrypto.Unwrap(file.Slots.Password, password));
    }

    private static VaultSession Open(byte[] bytes, RecoveryPhrase phrase)
    {
        if (VaultFile.ReadVersion(bytes) == LegacyVault.Version) throw NoRecoveryPhrase();
        var file = VaultFile.Parse(bytes);
        return Open(file, VaultCrypto.Unwrap(file.Slots.Recovery ?? throw NoRecoveryPhrase(), phrase));
    }

    private static VaultSession Open(VaultFile file, Key dataKey)
    {
        try
        {
            return new VaultSession(dataKey, file, file.OpenPayload(dataKey));
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }
    }

    // The original stays in place until the new file has been read back successfully and a copy of the original is on disk.
    private VaultSession Upgrade(byte[] original, string password)
    {
        var accounts = LegacyVault.Open(original, password);
        VaultSession? session = null;
        try
        {
            var upgraded = NewFile(password, accounts, null, out var dataKey).Serialize();
            dataKey.Dispose();

            session = Open(upgraded, password);
            if (!HaveSameContent(accounts, session.Accounts))
                throw new VaultCorruptException("The vault couldn't be upgraded. Your original file is unchanged.");

            var copy = FreePath("data.v1");
            AtomicFile.Write(copy, original, overwrite: false);
            try
            {
                AtomicFile.Write(VaultPath, upgraded, overwrite: true);
            }
            catch
            {
                AtomicFile.TryDelete(copy);
                throw;
            }

            return session;
        }
        catch
        {
            session?.Dispose();
            throw;
        }
        finally
        {
            Zero(accounts);
        }
    }

    private string FreePath(string name)
    {
        var path = Path.Combine(_directory, $"{name}.vault");
        for (var i = 2; Path.Exists(path); i++) path = Path.Combine(_directory, $"{name}-{i}.vault");
        return path;
    }

    private static bool HaveSameContent(IReadOnlyList<Account> left, IReadOnlyList<Account> right)
    {
        var leftBytes = PayloadCodec.Encode(left);
        var rightBytes = PayloadCodec.Encode(right);
        try
        {
            return leftBytes.AsSpan().SequenceEqual(rightBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(leftBytes);
            CryptographicOperations.ZeroMemory(rightBytes);
        }
    }

    private void SetPassword(VaultSession session, string next)
    {
        var file = NewFile(next, session.Accounts, session.File.Slots.Recovery?.PublicKey, out var dataKey);
        try
        {
            AtomicFile.Write(VaultPath, file.Serialize(), overwrite: true);
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }

        session.Adopt(dataKey, file, session.Accounts);
    }

    // A fresh data key with a password slot, and a recovery slot if there is a key for one. The caller disposes the data key.
    private VaultFile NewFile(string password, IReadOnlyList<Account> accounts, byte[]? recoveryKey, out Key dataKey)
    {
        dataKey = VaultCrypto.NewDataKey();
        try
        {
            var slots = new KeySlots
            {
                Password = VaultCrypto.WrapWithPassword(dataKey, password, _cost),
                Recovery = recoveryKey is null ? null : VaultCrypto.WrapForRecovery(dataKey, recoveryKey)
            };
            return VaultFile.Seal(dataKey, slots, accounts);
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }
    }

    private void Save(VaultSession session, KeySlots slots, IReadOnlyList<Account> accounts) =>
        session.Adopt(session.DataKey, Write(session, slots, accounts), accounts);

    private VaultFile Write(VaultSession session, KeySlots slots, IReadOnlyList<Account> accounts)
    {
        var file = VaultFile.Seal(session.DataKey, slots, accounts);
        AtomicFile.Write(VaultPath, file.Serialize(), overwrite: true);
        return file;
    }

    private static void Revert(VaultSession session, Account live)
    {
        var saved = session.File.OpenPayload(session.DataKey);
        var match = saved.Single(account => account.Id == live.Id);
        Assign(live, match);
        Zero(saved.Where(account => !ReferenceEquals(account, match)));
    }

    private KeySlots? ReadSlots() => _session is not null ? _session.File.Slots : File.Exists(VaultPath) ? ReadSlots(VaultPath) : null;

    // Null for a legacy file.
    private static KeySlots? ReadSlots(string path)
    {
        var bytes = VaultFile.Read(path);
        return VaultFile.ReadVersion(bytes) == LegacyVault.Version ? null : VaultFile.Parse(bytes).Slots;
    }

    private static bool HasSlot(Func<object?> read)
    {
        try
        {
            return read() is not null;
        }
        catch (Exception ex) when (ex is VaultCorruptException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static InvalidOperationException NoQuickUnlock() => new("Quick unlock isn't set up.");

    private static InvalidOperationException NoRecoveryPhrase() => new("This file has no recovery phrase.");

    private static Account Find(VaultSession session, Guid id) =>
        session.Accounts.FirstOrDefault(account => account.Id == id) ?? throw new KeyNotFoundException("That account no longer exists.");

    private static bool IsSameCredential(Account a, Account b) =>
        a.Type == b.Type && a.Algorithm == b.Algorithm && a.Digits == b.Digits && a.Period == b.Period
        && a.Secret.AsSpan().SequenceEqual(b.Secret);

    private static Account Copy(Account source)
    {
        var copy = new Account { Id = source.Id };
        Assign(copy, source);
        copy.Secret = source.Secret?.ToArray() ?? [];
        return copy;
    }

    private static void Assign(Account target, Account source)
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

    private static void CheckNewPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length < MinPasswordLength) throw new ArgumentException($"Use at least {MinPasswordLength} characters.");
    }

    private static void Zero(IEnumerable<Account> accounts)
    {
        foreach (var account in accounts) CryptographicOperations.ZeroMemory(account.Secret);
    }
}
