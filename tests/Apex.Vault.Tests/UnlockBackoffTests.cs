namespace Apex.Vault.Tests;

public sealed class UnlockBackoffTests
{
    private long _now;

    [Fact]
    public void Waits_from_the_fifth_failure_and_doubles_up_to_a_minute()
    {
        var backoff = new UnlockBackoff(() => _now);
        var waits = new List<int>();
        for (var i = 0; i < 13; i++)
        {
            backoff.AddFailure();
            waits.Add(backoff.RemainingSeconds);
        }

        Assert.Equal([0, 0, 0, 0, 1, 2, 4, 8, 16, 32, 60, 60, 60], waits);
    }

    [Fact]
    public void The_wait_runs_out_and_a_success_clears_the_count()
    {
        var backoff = new UnlockBackoff(() => _now);
        for (var i = 0; i < 7; i++) backoff.AddFailure();
        Assert.Equal(4, backoff.RemainingSeconds);
        _now += 3001;
        Assert.Equal(1, backoff.RemainingSeconds);
        _now += 999;
        Assert.Equal(0, backoff.RemainingSeconds);

        backoff.Reset();
        for (var i = 0; i < 4; i++) backoff.AddFailure();
        Assert.Equal(0, backoff.RemainingSeconds);
    }
}
