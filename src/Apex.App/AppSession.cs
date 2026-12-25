using System.Security.Cryptography;
using Apex.Design;
using Apex.Vault;

namespace Apex.App;

public readonly record struct UnlockOutcome(string? Error, bool Damaged, bool Upgraded);

// What an app of the family does on any system: lock, unlock, save, ask who is there, and say how it went.
// A system's shell derives from this class and adds the window and the screens. Use it from the thread that draws the window.
public abstract class AppSession
{
    private readonly MemoryCleanup _cleanup;
    private (string Message, ToastKind Kind)? _heldToast;

    protected AppSession(AppIdentity app, IVault vault)
    {
        (App, Vault) = (app, vault);
        Runner = new VaultRunner(vault);
        Runner.LockedLate += () =>
        {
            if (Closing) return;
            ShowLock();
            FreeMemorySoon();
        };
        _cleanup = new MemoryCleanup(vault, () => !Closing && !IsWindowVisible);
        Settings = new AppSettings(app.DataDirectory, app.DefaultAccent);
        Settings.Load();
    }

    public AppIdentity App { get; }
    // For reading. Work that changes it or runs a KDF goes through RunVaultAsync, TrySaveAsync or AttemptAsync.
    public IVault Vault { get; }
    public VaultRunner Runner { get; }
    public AppSettings Settings { get; }

    // What the shell supplies

    public abstract IQuickUnlockDevice Device { get; }

    // Replaces whatever is on screen, and drops every view that shows what is in the vault.
    public abstract void ShowLock();
    public abstract void ShowHome();

    protected abstract bool IsWindowVisible { get; }
    protected abstract void ShowToast(string message, ToastKind kind);
    // Closes the open dialog, if any, as if the user had cancelled it. Open menus close with the view they belong to.
    protected abstract void CloseDialog();
    protected abstract void ClearClipboardIfOurs();
    // Stays open and shows the message whenever `check` returns one. True once it returned null.
    protected abstract Task<bool> AskPasswordAsync(string title, string message, string confirmText, Func<string, Task<string?>> check);

    // Locking

    // Set when the app starts to exit. Nothing locks, unlocks or shows after that.
    protected bool Closing { get; set; }

    // Goes up with every lock. Whatever waited for the user compares it afterwards: an answer from before a lock no longer counts.
    protected int LockCount { get; private set; }

    // Wipes the vault, clears the clipboard if it holds our secret, returns to the lock view. Does not raise a hidden window.
    // The vault goes first: the system may freeze or end the process straight after it announces the end of a session. Safe to repeat.
    public void LockVault()
    {
        if (Closing) return;
        LockCount++;
        Runner.Lock();
        ClearClipboardIfOurs();
        CloseDialog();
        ShowLock();
        FreeMemorySoon();
    }

    // For a shell to call when it hides the window. Does nothing while the vault is open or the window shows.
    protected void FreeMemorySoon() => _ = _cleanup.RequestAsync();

    // Called after an unexpected error. False when even locking fails, and the process should end.
    protected bool TryRecover()
    {
        try
        {
            LockVault();
            Toast($"Something went wrong, so {App.Name} locked itself. Your {App.Item}s are safe.", ToastKind.Error);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // Unlocking

    public Task<string?> CreateVaultAsync(string password) => AttemptAsync(vault => vault.Create(password));

    public async Task<UnlockOutcome> UnlockAsync(string password)
    {
        var (damaged, upgraded) = (false, false);
        var error = await AttemptAsync(vault =>
        {
            var copies = vault.FindOldCopies().Count;
            try { vault.Unlock(password); }
            catch (VaultCorruptException ex)
            {
                damaged = !ex.NeedsUpdate;
                throw;
            }
            upgraded = vault.FindOldCopies().Count > copies;
        });
        return new(error, damaged, upgraded);
    }

    // `requested` is false when the app asks by itself. Someone who cancels that already knows, so there is no message.
    public async Task<(bool Unlocked, string? Error)> UnlockWithDeviceAsync(bool requested)
    {
        var lockCount = LockCount;
        byte[]? signature = null;
        try
        {
            signature = await Device.SignAsync(Vault.QuickUnlockChallenge);
            if (lockCount != LockCount) return (false, null);
            if (signature is null) return (false, requested ? $"{Device.Name} didn't work. Use your master password." : null);
            await RunVaultAsync(vault => vault.UnlockWithSignature(signature));
            Runner.Backoff.Reset();
            return (true, null);
        }
        catch (Exception ex) when (ex is not VaultLockedException)
        {
            return (false, $"{Device.Name} couldn't unlock the vault. Use your master password.");
        }
        finally
        {
            if (signature is not null) CryptographicOperations.ZeroMemory(signature);
        }
    }

    // Asks for Windows Hello or Touch ID when it's on, otherwise (or when that fails) for the master password.
    public async Task<bool> ConfirmIdentityAsync(string title, string message)
    {
        var lockCount = LockCount;
        if (Vault.HasQuickUnlock)
        {
            var signature = await Device.SignAsync(Vault.QuickUnlockChallenge);
            try
            {
                if (lockCount != LockCount) return false;
                if (signature is not null && await RunVaultAsync(vault => vault.VerifySignature(signature))) return lockCount == LockCount;
            }
            finally
            {
                if (signature is not null) CryptographicOperations.ZeroMemory(signature);
            }
        }
        return await ConfirmMasterPasswordAsync(title, message, "Continue") && lockCount == LockCount;
    }

    public Task<bool> ConfirmMasterPasswordAsync(string title, string message, string confirmText) =>
        AskPasswordAsync(title, message, confirmText, password => AttemptAsync(vault =>
        {
            if (!vault.VerifyPassword(password)) throw new WrongPasswordException();
        }));

    // Vault work

    // Everything here goes through the VaultRunner: one at a time, off the UI thread.
    // Throws VaultLockedException if the app was locked meanwhile, so callers never carry on with a locked vault.
    public Task<TResult> RunVaultAsync<TResult>(Func<IVault, TResult> work) => Runner.RunAsync(() => work(Vault));
    public Task RunVaultAsync(Action<IVault> work) => RunVaultAsync(vault => { work(vault); return true; });

    // Saves a change. On failure the user is told that it wasn't saved.
    public async Task<bool> TrySaveAsync(Action<IVault> change)
    {
        try
        {
            await RunVaultAsync(change);
            return true;
        }
        catch (VaultLockedException)
        {
            return false;
        }
        catch (Exception ex)
        {
            Toast(UserText.NotSaved(ex), ToastKind.Error);
            return false;
        }
    }

    // Runs work that checks a password or recovery phrase. Null on success, otherwise a message for the user.
    public Task<string?> AttemptAsync(Action<IVault> work, UnlockBackoff? backoff = null) => Runner.AttemptAsync(() => work(Vault), backoff);

    // `done` runs whenever the work went through, even when the window was closed or the app locked before it finished.
    private async Task<string?> AttemptAsync(Action<IVault> work, Action done, UnlockBackoff? backoff = null)
    {
        var finished = false;
        var error = await AttemptAsync(vault => { work(vault); finished = true; }, backoff);
        if (!finished) return error;
        done();
        return null;
    }

    // Entry point for asynchronous event handlers.
    public void Run(Func<Task> work) => _ = RunSafelyAsync(work);

    private async Task RunSafelyAsync(Func<Task> work)
    {
        try { await work(); }
        catch (VaultLockedException) { }
        catch (Exception ex) { Toast(UserText.Describe(ex), ToastKind.Error); }
    }

    // Password, recovery phrase and quick unlock. A returned string is a message for the open dialog, null means it worked.

    public Task<string?> ChangePasswordAsync(string current, string next)
    {
        var hadDevice = Vault.HasQuickUnlock;
        return AttemptAsync(vault => vault.ChangePassword(current, next), () => PasswordChanged(hadDevice, "Password changed."));
    }

    public Task<string?> CheckPhraseAsync(RecoveryPhrase phrase) => AttemptAsync(vault =>
    {
        if (!vault.VerifyRecoveryPhrase(phrase)) throw new WrongRecoveryPhraseException();
    });

    // Unlocks with the phrase and sets a new password.
    public async Task<string?> RecoverAsync(RecoveryPhrase phrase, string password)
    {
        var hadDevice = Vault.HasQuickUnlock;
        if (await AttemptAsync(vault => vault.Recover(phrase, password)) is { } error) return error;
        ShowHome();
        PasswordChanged(hadDevice, "Password changed. Your 12 words still work.");
        return null;
    }

    public async Task<string?> SavePhraseAsync(RecoveryPhrase phrase)
    {
        try
        {
            await RunVaultAsync(vault => vault.SetRecoveryPhrase(phrase));
        }
        catch (Exception ex) when (ex is not VaultLockedException)
        {
            return $"Your phrase wasn't saved. {UserText.Describe(ex)}";
        }
        Toast("Your recovery phrase is ready.", ToastKind.Success);
        return null;
    }

    public async Task TurnOnQuickUnlockAsync()
    {
        if (!await ConfirmMasterPasswordAsync($"Turn on {Device.Name}", "Enter your master password first. You can always unlock with it, too.", "Continue")) return;
        var challenge = QuickUnlock.NewChallenge();
        var signature = await Device.EnrollAsync(challenge);
        if (signature is null)
        {
            Toast($"{Device.Name} wasn't turned on. Try again when you're ready.");
            return;
        }
        try
        {
            if (await TrySaveAsync(vault => vault.EnableQuickUnlock(challenge, signature))) Toast($"{Device.Name} is on.", ToastKind.Success);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(signature);
        }
    }

    public async Task TurnOffQuickUnlockAsync()
    {
        if (await TrySaveAsync(vault => vault.DisableQuickUnlock())) await Device.RemoveAsync();
    }

    // A new password also replaces the data key, so the device's key no longer opens anything.
    private void PasswordChanged(bool hadDevice, string message)
    {
        Toast(hadDevice ? $"Password changed. Turn {Device.Name} on again to keep using it." : message, ToastKind.Success);
        if (hadDevice) _ = Device.RemoveAsync();
    }

    // Backups

    public Task<string?> ExportBackupAsync(string path, string password) => AttemptAsync(vault =>
    {
        if (!vault.VerifyPassword(password)) throw new WrongPasswordException();
        vault.ExportBackup(path, password);
    }, () => Toast("Backup saved.", ToastKind.Success));

    public Task<string?> ImportBackupAsync(string path, string password) => ImportAsync(vault => vault.ImportBackup(path, password));
    public Task<string?> ImportBackupAsync(string path, RecoveryPhrase phrase) => ImportAsync(vault => vault.ImportBackup(path, phrase));

    private Task<string?> ImportAsync(Func<IVault, ImportResult> import)
    {
        var result = default(ImportResult);
        return AttemptAsync(vault => result = import(vault), () => ToastAdded(result), Runner.ImportBackoff);
    }

    // Messages

    // A message for a hidden window waits until the user opens it.
    public void Toast(string message, ToastKind kind = ToastKind.Info)
    {
        if (IsWindowVisible) ShowToast(message, kind);
        else _heldToast = (message, kind);
    }

    public void ToastAdded(ImportResult result) => Toast(UserText.Describe(result, App.Item), result.Added > 0 ? ToastKind.Success : ToastKind.Info);

    protected void ShowHeldToast()
    {
        if (_heldToast is var (message, kind)) ShowToast(message, kind);
        _heldToast = null;
    }
}
