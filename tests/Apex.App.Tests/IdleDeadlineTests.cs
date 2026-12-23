namespace Apex.App.Tests;

public sealed class IdleDeadlineTests
{
    private readonly AppSettings _settings = new(Path.GetTempPath(), "#7C73FF") { AutoLockMinutes = 5 };
    private TimeSpan _now = TimeSpan.FromHours(3);
    private readonly IdleDeadline _deadline;

    public IdleDeadlineTests() => _deadline = new IdleDeadline(_settings, () => _now);

    private void Wait(double seconds) => _now += TimeSpan.FromSeconds(seconds);

    [Fact]
    public void Passes_after_the_chosen_time_without_input()
    {
        Wait(299.9);
        Assert.False(_deadline.HasPassed);
        Wait(0.1);
        Assert.True(_deadline.HasPassed);
    }

    [Fact]
    public void Input_moves_it_but_not_once_it_has_passed()
    {
        Wait(200);
        Assert.True(_deadline.TryExtend());
        Wait(200);
        Assert.False(_deadline.HasPassed);
        Wait(3600);
        Assert.False(_deadline.TryExtend());
        Assert.True(_deadline.HasPassed);
        _deadline.Restart();
        Assert.False(_deadline.HasPassed);
    }

    [Fact]
    public void Looks_again_soon_enough_to_notice_a_shorter_time_or_a_sleep()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), _deadline.NextCheck);
        Wait(297);
        Assert.Equal(TimeSpan.FromSeconds(3), _deadline.NextCheck);
        Wait(60);
        Assert.Equal(TimeSpan.Zero, _deadline.NextCheck);

        _deadline.Restart();
        Wait(90);
        _settings.AutoLockMinutes = 1;
        Assert.True(_deadline.HasPassed);
    }
}
