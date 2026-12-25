using Apex.Vault;

namespace Apex.App.Tests;

public sealed class VaultRunnerTests : IDisposable
{
    private const string Password = "marble-kite-lantern-42";

    private sealed class Thing { public Guid Id { get; set; } }

    private sealed class Things : VaultItems<Thing>
    {
        public override Guid IdOf(Thing item) => item.Id;
        public override IEnumerable<byte[]> SecretsOf(Thing item) => [];
        public override Thing Copy(Thing item, Guid id) => new() { Id = id };
        public override void Assign(Thing target, Thing source) { }
        public override void Validate(Thing item) { }
        public override bool AreSame(Thing a, Thing b) => false;
        public override int HashOf(Thing item) => item.Id.GetHashCode();
    }

    private readonly string _dir = Directory.CreateTempSubdirectory("apex-app-test-").FullName;
    private readonly Vault<Thing> _vault;
    private readonly VaultRunner _runner;

    public VaultRunnerTests()
    {
        _vault = new Vault<Thing>("TestApp", _dir, new Things());
        _runner = new VaultRunner(_vault);
    }

    private Task Create() => _runner.RunAsync(() => { _vault.Create(Password); return true; });

    [Fact]
    public async Task Work_runs_one_at_a_time()
    {
        var running = 0;
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => _runner.RunAsync(() =>
        {
            Assert.Equal(1, Interlocked.Increment(ref running));
            Thread.Sleep(5);
            Interlocked.Decrement(ref running);
            return i;
        })));
        Assert.Equal(Enumerable.Range(0, 8), results);
    }

    [Fact]
    public async Task Locking_an_idle_vault_is_immediate()
    {
        await Create();
        Assert.Equal(VaultState.Unlocked, _vault.State);
        _runner.Lock();
        Assert.Equal(VaultState.Locked, _vault.State);
        _runner.Lock();
    }

    [Fact]
    public async Task A_lock_during_work_wins_when_the_work_ends()
    {
        await Create();
        var late = 0;
        _runner.LockedLate += () => late++;
        using var started = new ManualResetEventSlim();
        using var finish = new ManualResetEventSlim();
        var work = _runner.RunAsync(() => { started.Set(); finish.Wait(); return 1; });
        started.Wait();

        _runner.Lock();
        Assert.Equal(VaultState.Unlocked, _vault.State);
        finish.Set();

        await Assert.ThrowsAsync<VaultLockedException>(() => work);
        Assert.Equal(VaultState.Locked, _vault.State);
        Assert.Equal(1, late);

        // The next operation is not affected.
        await _runner.RunAsync(() => { _vault.Unlock(Password); return true; });
        Assert.Equal(VaultState.Unlocked, _vault.State);
    }

    [Fact]
    public async Task An_unlock_that_finishes_after_a_lock_stays_locked()
    {
        await Create();
        _runner.Lock();
        using var started = new ManualResetEventSlim();
        using var finish = new ManualResetEventSlim();
        var attempt = _runner.AttemptAsync(() => { started.Set(); finish.Wait(); _vault.Unlock(Password); });
        started.Wait();
        _runner.Lock();
        finish.Set();
        Assert.Equal("The vault is locked. Unlock it and try again.", await attempt);
        Assert.Equal(VaultState.Locked, _vault.State);
    }

    [Fact]
    public async Task Wrong_guesses_make_the_next_one_wait_without_touching_the_vault()
    {
        var calls = 0;
        void Guess() { calls++; throw new WrongPasswordException(); }
        for (var i = 0; i < 5; i++) Assert.Equal("That password isn't right.", await _runner.AttemptAsync(Guess));
        Assert.StartsWith("Too many tries. Wait 1 s", await _runner.AttemptAsync(Guess));
        Assert.Equal(5, calls);
        // Importing a backup has its own count.
        Assert.Null(await _runner.AttemptAsync(() => { }, _runner.ImportBackoff));
    }

    [Fact]
    public async Task Other_errors_do_not_count_as_guesses()
    {
        for (var i = 0; i < 10; i++) Assert.NotNull(await _runner.AttemptAsync(() => throw new IOException("x", 1)));
        Assert.Equal(0, _runner.Backoff.RemainingSeconds);
    }

    [Fact]
    public async Task Closing_waits_for_running_work_and_starts_nothing_new()
    {
        await Create();
        using var started = new ManualResetEventSlim();
        using var finish = new ManualResetEventSlim();
        var work = _runner.RunAsync(() => { started.Set(); finish.Wait(); return _vault.State; });
        started.Wait();
        var close = _runner.CloseAsync();
        Assert.False(close.IsCompleted);
        finish.Set();
        Assert.Equal(VaultState.Unlocked, await work);
        await close;
        Assert.Equal(VaultState.Locked, _vault.State);
        var never = _runner.RunAsync(() => 1);
        Assert.NotSame(never, await Task.WhenAny(never, Task.Delay(100)));
        _runner.Lock();
    }

    public void Dispose()
    {
        _vault.Dispose();
        Directory.Delete(_dir, recursive: true);
    }
}
