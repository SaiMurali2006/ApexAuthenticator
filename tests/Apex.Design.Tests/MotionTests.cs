namespace Apex.Design.Tests;

public sealed class MotionTests
{
    private static IEnumerable<Spring> All => typeof(Motion).GetProperties().Select(property => (Spring)property.GetValue(null)!);

    [Fact]
    public void Nothing_takes_longer_than_half_a_second() =>
        Assert.All(All, spring => Assert.InRange(spring.SettleMs, 1, 500));

    [Fact]
    public void A_spring_starts_at_the_start_and_ends_at_the_end() => Assert.All(All, spring =>
    {
        Assert.Equal(1, spring.Left(0), 9);
        // Slow at first: a spring has no speed before it starts.
        Assert.InRange(spring.Left(1), 0.98, 1);
        Assert.InRange(spring.Left(spring.SettleMs), -0.03, 0.095);
        Assert.InRange(Math.Abs(spring.Left(2 * spring.SettleMs)), 0, 0.005);
    });

    [Fact]
    public void Opening_bounces_and_closing_does_not()
    {
        static double Lowest(Spring spring) => Enumerable.Range(0, 1000).Min(ms => spring.Left(ms));
        Assert.InRange(Lowest(Motion.Open), -0.1, -0.02);
        Assert.InRange(Lowest(Motion.Close), -0.001, 0);
    }

    [Theory]
    [InlineData("github", "G")]
    [InlineData("  élan", "É")]
    [InlineData("", "?")]
    [InlineData("  ", "?")]
    [InlineData("👩‍💻 Work", "👩‍💻")]
    public void A_letter_tile_shows_the_first_character(string name, string letter) => Assert.Equal(letter, AvatarColors.LetterFor(name));
}
