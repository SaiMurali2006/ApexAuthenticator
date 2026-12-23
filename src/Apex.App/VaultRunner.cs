using Apex.Vault;

namespace Apex.App;

// The only door to an app's vault. A vault isn't thread-safe and its KDFs are slow, so work runs one at a time and off the caller's thread.
// Locking always wins: it happens at once, or as soon as the running work is done, and that work then ends in VaultLockedException,
// so callers never carry on with a locked vault.
public sealed class VaultRunner(IVault vault)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lock _sync = new();
    private bool _lockPending;

    // Raised when a lock that had to wait for running work is done.
    public event Action? LockedLate;

    // Counts failures of the master password and the recovery phrase.
    public UnlockBackoff Backoff { get; } = new();
    // Separate, so a mistyped backup password doesn't hold up unlocking.
    public UnlockBackoff ImportBackoff { get; } = new();

    // Safe to repeat, and never waits: the system may freeze or end the process straight after it announces the end of a session.
    public void Lock()
    {
        lock (_sync)
        {
            if (!_gate.Wait(0))
            {
                _lockPending = true;
                return;
            }

            try { vault.Lock(); }
            finally { _gate.Release(); }
        }
    }

    public async Task<TResult> RunAsync<TResult>(Func<TResult> work)
    {
        await _gate.WaitAsync();
        TResult result;
        var locked = false;
        try
        {
            result = await Task.Run(work);
        }
        finally
        {
            lock (_sync)
            {
                if (_lockPending)
                {
                    vault.Lock();
                    (_lockPending, locked) = (false, true);
                }
                _gate.Release();
            }

            if (locked) LockedLate?.Invoke();
        }

        return locked ? throw new VaultLockedException() : result;
    }

    // Runs work that checks a password or recovery phrase. Null on success, otherwise a message for the user.
    public async Task<string?> AttemptAsync(Action work, UnlockBackoff? backoff = null)
    {
        backoff ??= Backoff;
        if (backoff.RemainingSeconds is > 0 and var wait) return $"Too many tries. Wait {wait} s and try again.";
        try
        {
            await RunAsync(() => { work(); return true; });
            backoff.Reset();
            return null;
        }
        catch (Exception ex)
        {
            if (ex is WrongPasswordException or WrongRecoveryPhraseException) backoff.AddFailure();
            return UserText.Describe(ex);
        }
    }

    // Lets running work finish and keeps anything else from starting, then locks for good.
    public async Task CloseAsync()
    {
        await _gate.WaitAsync();
        vault.Dispose();
    }
}
