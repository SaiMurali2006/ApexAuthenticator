namespace Apex.Otp.Tests;

public sealed class NextCodeTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_005_250);

    private static Account Every(int seconds, OtpType type = OtpType.Totp) => new() { Secret = [1], Period = seconds, Type = type };

    [Fact]
    public void The_earliest_change_counts() =>
        Assert.Equal(TimeSpan.FromSeconds(4.75), OtpGenerator.UntilNextCode([Every(60), Every(30), Every(300)], Now));

    [Fact]
    public void Counter_based_codes_never_change_by_themselves()
    {
        Assert.Null(OtpGenerator.UntilNextCode([Every(30, OtpType.Hotp)], Now));
        Assert.Null(OtpGenerator.UntilNextCode([], Now));
    }

    [Fact]
    public void The_code_changes_exactly_then()
    {
        var account = Every(30);
        var change = Now + OtpGenerator.UntilNextCode([account], Now)!.Value;
        Assert.Equal(OtpGenerator.Generate(account, Now), OtpGenerator.Generate(account, change.AddMilliseconds(-1)));
        Assert.NotEqual(OtpGenerator.Generate(account, Now), OtpGenerator.Generate(account, change));
    }
}
