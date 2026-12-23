using Apex.Vault;

namespace Apex.App.Tests;

public sealed class PasswordAndPhraseTests
{
    [Theory]
    [InlineData("short", "short", "Use at least 10 characters.")]
    [InlineData("password123", "password123", "That password is too easy to guess.")]
    [InlineData("marble-kite-lantern-42", "marble-kite-lantern-43", "The two passwords don't match.")]
    public void A_new_password_says_what_to_change(string password, string repeated, string start) =>
        Assert.StartsWith(start, NewPassword.FindProblem(password, repeated));

    [Fact]
    public void A_good_password_typed_twice_is_fine() =>
        Assert.Null(NewPassword.FindProblem("marble-kite-lantern-42", "marble-kite-lantern-42"));

    [Fact]
    public void Three_different_words_are_asked_in_order()
    {
        for (var i = 0; i < 200; i++)
        {
            var picked = PhraseCheck.PickWords().ToList();
            Assert.Equal(3, picked.Distinct().Count());
            Assert.Equal(picked.Order(), picked);
            Assert.All(picked, index => Assert.InRange(index, 0, RecoveryPhrase.WordCount - 1));
        }
    }

    [Fact]
    public void A_word_matches_in_any_case_and_with_spaces_around_it()
    {
        using var phrase = RecoveryPhrase.Create();
        Assert.True(PhraseCheck.Matches(phrase, 4, $"  {phrase.Words[4].ToUpperInvariant()} "));
        Assert.False(PhraseCheck.Matches(phrase, 4, phrase.Words[4] + "x"));
        Assert.False(PhraseCheck.Matches(phrase, 4, ""));
    }
}
