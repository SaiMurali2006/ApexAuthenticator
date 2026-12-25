using System.Security.Cryptography;
using NSec.Cryptography;

namespace Apex.Vault;

// One encrypted file holding a list of items. `app` is bound into every key and ciphertext: it can't change once files exist,
// and no two apps may share one. Every change saves atomically before returning; if the save throws, the list in memory is unchanged.
public sealed class Vault<T> : IVault where T : class
{
    private readonly string _directory;
    private readonly VaultItems<T> _items;
    private readonly KdfCost _cost;
    private readonly VaultFormat<T> _format;
    private VaultSession<T>? _session;

    public Vault(string app, string directory, VaultItems<T> items) : this(app, directory, items, KdfCost.Default)
    {
    }

    internal Vault(string app, string directory, VaultItems<T> items, KdfCost cost)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(app);
        _directory = directory;
        _items = items;
        _cost = cost;
        _format = new VaultFormat<T>(app, items);
        VaultPath = Path.Combine(directory, "data.vault");
    }

    public string VaultPath { get; }
    public VaultState State => _session is not null ? VaultState.Unlocked : File.Exists(VaultPath) ? VaultState.Locked : VaultState.Missing;
    public int Count => Items.Count;
    // Empty while locked. The items are live objects; change them through Update.
    public IReadOnlyList<T> Items => _session?.Items ?? (IReadOnlyList<T>)[];

    private VaultSession<T> Session => _session ?? throw new VaultLockedException();

    public void Create(string password)
    {
        CheckNewPassword(password);
        if (State != VaultState.Missing) throw new InvalidOperationException("A vault already exists.");

        Directory.CreateDirectory(_directory);
        var file = NewFile(password, [], null, out var dataKey);
        try
        {
            AtomicFile.Write(VaultPath, VaultFormat.Serialize(file), overwrite: false);
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }

        _session = new VaultSession<T>(_items, dataKey, file, []);
    }

    public void Unlock(string password)
    {
        var bytes = _format.Read(VaultPath);
        var session = IsVersion1(bytes) ? Upgrade(bytes, password) : Open(bytes, password);
        Lock();
        _session = session;
    }

    public bool VerifyPassword(string password)
    {
        try
        {
            if (_session is not null)
            {
                _format.Crypto.Unwrap(_session.File.Slots.Password, password).Dispose();
                return true;
            }

            var bytes = _format.Read(VaultPath);
            if (IsVersion1(bytes)) Zero(OpenVersion1(bytes, password));
            else _format.Crypto.Unwrap(_format.Parse(bytes).Slots.Password, password).Dispose();
            return true;
        }
        catch (WrongPasswordException)
        {
            return false;
        }
    }

    public void ChangePassword(string current, string next)
    {
        var session = Session;
        CheckNewPassword(next);
        _format.Crypto.Unwrap(session.File.Slots.Password, current).Dispose();
        SetPassword(session, next);
    }

    public void Lock()
    {
        _session?.Dispose();
        _session = null;
    }

    public void Dispose() => Lock();

    // Items

    // As it is now. Null when it is gone or the vault is locked. An item kept from before a lock is wiped, so look it up again before using it.
    public T? Get(Guid id) => Items.FirstOrDefault(item => _items.IdOf(item) == id);

    // Skips items that are the same as one already present, see VaultItems.AreSame. Keeps its own copies.
    public ImportResult AddRange(IEnumerable<T> items)
    {
        var session = Session;
        var all = session.Items.ToList();
        var ids = all.Select(_items.IdOf).ToHashSet();
        var known = new HashSet<T>(all, EqualityComparer<T>.Create((a, b) => _items.AreSame(a!, b!), _items.HashOf));
        var added = new List<T>();
        var skipped = 0;

        try
        {
            foreach (var item in items)
            {
                _items.Validate(item);
                if (known.Contains(item))
                {
                    skipped++;
                    continue;
                }

                var id = _items.IdOf(item);
                while (id == Guid.Empty || !ids.Add(id)) id = Guid.NewGuid();
                var copy = _items.Copy(item, id);
                added.Add(copy);
                all.Add(copy);
                known.Add(copy);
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

    // Finds the item by id. The object in Items stays the same one and takes over the new values.
    public void Update(T item)
    {
        var session = Session;
        var id = _items.IdOf(item);
        var live = Find(session, id);
        T? copy = null;
        VaultFile file;
        try
        {
            _items.Validate(item);
            copy = _items.Copy(item, id);
            file = Write(session, session.File.Slots, session.Items.Select(x => ReferenceEquals(x, live) ? copy : x).ToList());
        }
        catch
        {
            if (copy is not null) Zero([copy]);
            // The caller may have edited the live object itself, so put back what was last saved.
            if (ReferenceEquals(item, live)) Revert(session, live);
            throw;
        }

        _items.Assign(live, copy);
        session.Adopt(session.DataKey, file, session.Items);
    }

    public void Remove(Guid id)
    {
        var session = Session;
        var item = Find(session, id);
        Save(session, session.File.Slots, session.Items.Where(x => !ReferenceEquals(x, item)).ToList());
    }

    public void Move(Guid id, int newIndex)
    {
        var session = Session;
        var item = Find(session, id);
        ArgumentOutOfRangeException.ThrowIfNegative(newIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(newIndex, session.Items.Count);
        if (ReferenceEquals(session.Items[newIndex], item)) return;

        var all = session.Items.ToList();
        all.Remove(item);
        all.Insert(newIndex, item);
        Save(session, session.File.Slots, all);
    }

    // Quick unlock

    public bool HasQuickUnlock => HasSlot(() => ReadSlots()?.Hello);

    public byte[] QuickUnlockChallenge => (ReadSlots()?.Hello ?? throw NoQuickUnlock()).Challenge.ToArray();

    public void EnableQuickUnlock(byte[] challenge, byte[] signature)
    {
        var session = Session;
        if (challenge.Length != QuickUnlock.ChallengeSize) throw new ArgumentException("The challenge must come from QuickUnlock.NewChallenge.");
        // A short signature would make this slot the weakest way into the vault.
        if (signature.Length < VaultCrypto.KeySize) throw new ArgumentException("The signature is too short.");

        var hello = _format.Crypto.WrapWithSignature(session.DataKey, challenge, signature);
        Save(session, session.File.Slots with { Hello = hello }, session.Items);
    }

    public void DisableQuickUnlock()
    {
        var session = Session;
        if (session.File.Slots.Hello is null) return;
        Save(session, session.File.Slots with { Hello = null }, session.Items);
    }

    public void UnlockWithSignature(byte[] signature)
    {
        var bytes = _format.Read(VaultPath);
        if (IsVersion1(bytes)) throw NoQuickUnlock();
        var file = _format.Parse(bytes);
        var session = Open(file, _format.Crypto.Unwrap(file.Slots.Hello ?? throw NoQuickUnlock(), signature));
        Lock();
        _session = session;
    }

    public bool VerifySignature(byte[] signature)
    {
        try
        {
            _format.Crypto.Unwrap(Session.File.Slots.Hello ?? throw NoQuickUnlock(), signature).Dispose();
            return true;
        }
        catch (WrongPasswordException)
        {
            return false;
        }
    }

    // Recovery phrase

    public bool HasRecoveryPhrase => HasSlot(() => ReadSlots()?.Recovery);

    public bool BackupHasRecoveryPhrase(string path) => HasSlot(() => ReadSlots(path)?.Recovery);

    public void SetRecoveryPhrase(RecoveryPhrase phrase)
    {
        var session = Session;
        var recovery = _format.Crypto.WrapForRecovery(session.DataKey, _format.Crypto.RecoveryPublicKey(phrase));
        Save(session, session.File.Slots with { Recovery = recovery }, session.Items);
    }

    public void RemoveRecoveryPhrase()
    {
        var session = Session;
        if (session.File.Slots.Recovery is null) return;
        Save(session, session.File.Slots with { Recovery = null }, session.Items);
    }

    public bool VerifyRecoveryPhrase(RecoveryPhrase phrase)
    {
        try
        {
            Open(_format.Read(VaultPath), phrase).Dispose();
            return true;
        }
        catch (WrongRecoveryPhraseException)
        {
            return false;
        }
    }

    public void Recover(RecoveryPhrase phrase, string next)
    {
        CheckNewPassword(next);
        var session = Open(_format.Read(VaultPath), phrase);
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

    // Backup and old files

    public void ExportBackup(string path, string password)
    {
        var session = Session;
        CheckNewPassword(password);
        if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(VaultPath), StringComparison.OrdinalIgnoreCase))
            throw new IOException("That file is your vault. Choose another name for the backup.");

        var file = NewFile(password, session.Items, session.File.Slots.Recovery?.PublicKey, out var dataKey);
        dataKey.Dispose();
        AtomicFile.Write(path, VaultFormat.Serialize(file), overwrite: true);
    }

    public ImportResult ImportBackup(string path, RecoveryPhrase phrase)
    {
        _ = Session;
        using var backup = Open(_format.Read(path), phrase);
        return AddRange(backup.Items);
    }

    public ImportResult ImportBackup(string path, string password)
    {
        _ = Session;
        var bytes = _format.Read(path);
        if (IsVersion1(bytes))
        {
            var items = OpenVersion1(bytes, password);
            try
            {
                return AddRange(items);
            }
            finally
            {
                Zero(items);
            }
        }

        using var backup = Open(bytes, password);
        return AddRange(backup.Items);
    }

    public void SetAside()
    {
        if (State != VaultState.Locked) throw new InvalidOperationException("Only a locked vault can be set aside.");
        File.Move(VaultPath, FreePath("data.damaged"));
    }

    public IReadOnlyList<string> FindOldCopies() =>
        Directory.Exists(_directory)
            ? [.. Directory.EnumerateFiles(_directory, "data.v1*.vault"), .. Directory.EnumerateFiles(_directory, "data.vault.bak")]
            : [];

    public void DeleteOldCopies()
    {
        foreach (var path in FindOldCopies()) File.Delete(path);
    }

    private bool IsVersion1(byte[] bytes) => _format.ReadVersion(bytes) == VaultFormat.AppOwnedVersion;

    private IReadOnlyList<T> OpenVersion1(byte[] bytes, string password) =>
        _items.OpenVersion1(bytes, password) ?? throw VaultCorruptException.Damaged(_format.App);

    private VaultSession<T> Open(byte[] bytes, string password)
    {
        var file = _format.Parse(bytes);
        return Open(file, _format.Crypto.Unwrap(file.Slots.Password, password));
    }

    private VaultSession<T> Open(byte[] bytes, RecoveryPhrase phrase)
    {
        if (IsVersion1(bytes)) throw NoRecoveryPhrase();
        var file = _format.Parse(bytes);
        return Open(file, _format.Crypto.Unwrap(file.Slots.Recovery ?? throw NoRecoveryPhrase(), phrase));
    }

    private VaultSession<T> Open(VaultFile file, Key dataKey)
    {
        try
        {
            return new VaultSession<T>(_items, dataKey, file, _format.OpenPayload(file, dataKey));
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }
    }

    // The original stays in place until the new file has been read back successfully and a copy of the original is on disk.
    private VaultSession<T> Upgrade(byte[] original, string password)
    {
        var items = OpenVersion1(original, password);
        VaultSession<T>? session = null;
        try
        {
            var upgraded = VaultFormat.Serialize(NewFile(password, items, null, out var dataKey));
            dataKey.Dispose();

            session = Open(upgraded, password);
            if (!HaveSameContent(items, session.Items))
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
            Zero(items);
        }
    }

    private string FreePath(string name)
    {
        var path = Path.Combine(_directory, $"{name}.vault");
        for (var i = 2; Path.Exists(path); i++) path = Path.Combine(_directory, $"{name}-{i}.vault");
        return path;
    }

    private bool HaveSameContent(IReadOnlyList<T> left, IReadOnlyList<T> right)
    {
        var leftBytes = _format.Payload.Encode(left);
        var rightBytes = _format.Payload.Encode(right);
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

    private void SetPassword(VaultSession<T> session, string next)
    {
        var file = NewFile(next, session.Items, session.File.Slots.Recovery?.PublicKey, out var dataKey);
        try
        {
            AtomicFile.Write(VaultPath, VaultFormat.Serialize(file), overwrite: true);
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }

        session.Adopt(dataKey, file, session.Items);
    }

    // A fresh data key with a password slot, and a recovery slot if there is a key for one. The caller disposes the data key.
    private VaultFile NewFile(string password, IReadOnlyList<T> items, byte[]? recoveryKey, out Key dataKey)
    {
        dataKey = VaultCrypto.NewDataKey();
        try
        {
            var slots = new KeySlots
            {
                Password = _format.Crypto.WrapWithPassword(dataKey, password, _cost),
                Recovery = recoveryKey is null ? null : _format.Crypto.WrapForRecovery(dataKey, recoveryKey)
            };
            return _format.Seal(dataKey, slots, items);
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }
    }

    private void Save(VaultSession<T> session, KeySlots slots, IReadOnlyList<T> items) =>
        session.Adopt(session.DataKey, Write(session, slots, items), items);

    private VaultFile Write(VaultSession<T> session, KeySlots slots, IReadOnlyList<T> items)
    {
        var file = _format.Seal(session.DataKey, slots, items);
        AtomicFile.Write(VaultPath, VaultFormat.Serialize(file), overwrite: true);
        return file;
    }

    private void Revert(VaultSession<T> session, T live)
    {
        var saved = _format.OpenPayload(session.File, session.DataKey);
        var match = saved.Single(item => _items.IdOf(item) == _items.IdOf(live));
        _items.Assign(live, match);
        // The session must know the restored secrets, or locking could miss them after a later edit.
        session.Adopt(session.DataKey, session.File, session.Items);
        Zero(saved.Where(item => !ReferenceEquals(item, match)));
    }

    private KeySlots? ReadSlots() => _session is not null ? _session.File.Slots : File.Exists(VaultPath) ? ReadSlots(VaultPath) : null;

    // Null for a version 1 file.
    private KeySlots? ReadSlots(string path)
    {
        var bytes = _format.Read(path);
        return IsVersion1(bytes) ? null : _format.Parse(bytes).Slots;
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

    private T Find(VaultSession<T> session, Guid id) =>
        session.Items.FirstOrDefault(item => _items.IdOf(item) == id) ?? throw new KeyNotFoundException("That item no longer exists.");

    private static void CheckNewPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length < IVault.MinPasswordLength) throw new ArgumentException($"Use at least {IVault.MinPasswordLength} characters.");
    }

    private void Zero(IEnumerable<T> items)
    {
        foreach (var secret in items.SelectMany(_items.SecretsOf)) CryptographicOperations.ZeroMemory(secret);
    }
}
