using Apex.Vault;

namespace ApexPass.Core.Tests;

public sealed class PasswordGeneratorTests
{
    private const string LookAlikes = "Il1Oo0";

    private static readonly GeneratorOptions Phrase = new() { Words = true };

    public static TheoryData<bool, bool, bool, bool> Choices
    {
        get
        {
            var choices = new TheoryData<bool, bool, bool, bool>();
            for (var i = 0; i < 16; i++) choices.Add((i & 1) != 0, (i & 2) != 0, (i & 4) != 0, (i & 8) != 0);
            return choices;
        }
    }

    // Characters

    [Theory]
    [MemberData(nameof(Choices))]
    public void A_password_has_every_chosen_kind_of_character_and_no_other(bool capitals, bool digits, bool symbols, bool easyToRead)
    {
        foreach (var length in new[] { PasswordGenerator.MinLength, 20, PasswordGenerator.MaxLength })
        {
            var options = new GeneratorOptions { Length = length, Capitals = capitals, Digits = digits, Symbols = symbols, EasyToRead = easyToRead };
            for (var i = 0; i < 200; i++)
            {
                var password = PasswordGenerator.Create(options);
                Assert.Equal(length, password.Length);
                Assert.Contains(password, char.IsAsciiLetterLower);
                Assert.Equal(capitals, password.Any(char.IsAsciiLetterUpper));
                Assert.Equal(digits, password.Any(char.IsAsciiDigit));
                Assert.Equal(symbols, password.Any(c => !char.IsAsciiLetterOrDigit(c)));
                Assert.All(password, c => Assert.InRange(c, '!', '~'));
                if (easyToRead) Assert.DoesNotContain(password, c => LookAlikes.Contains(c));
            }
        }
    }

    [Fact]
    public void Every_character_of_every_set_turns_up()
    {
        var expected = PasswordGenerator.CharacterSets(new GeneratorOptions()).SelectMany(set => set).Order();
        Assert.Equal(26 + 26 + 10 + 12, expected.Count());
        Assert.Equal(expected, Enumerable.Range(0, 1000).SelectMany(_ => PasswordGenerator.Create(new GeneratorOptions())).Distinct().Order());
    }

    // Starting with one character of each set and filling up the rest would make some of these results more likely than others.
    [Fact]
    public void Every_possible_password_is_equally_likely()
    {
        const int Draws = 1000;
        string[] sets = ["ab", "1"];
        var possible = AllStrings("ab1", 3).Where(text => text.Contains('1') && text.Any(char.IsAsciiLetter)).ToList();
        Assert.Equal(PasswordGenerator.CountPasswords([2, 1], 3), possible.Count);

        var seen = Enumerable.Range(0, possible.Count * Draws).Select(_ => PasswordGenerator.DrawPassword(sets, 3)).CountBy(text => text).ToDictionary();
        Assert.Equal(possible.Order(), seen.Keys.Order());
        // Seven standard deviations, so chance alone doesn't fail this.
        Assert.All(seen.Values, count => Assert.InRange(count, Draws - 220, Draws + 220));
    }

    [Theory]
    [InlineData("ab", "", "", 4)]
    [InlineData("ab", "XY", "", 2)]
    [InlineData("abc", "X", "", 5)]
    [InlineData("abc", "XY", "1", 3)]
    [InlineData("ab", "XYZ", "12", 6)]
    [InlineData("ab", "X", "1", 2)]
    public void The_number_of_passwords_is_counted_exactly(string first, string second, string third, int length)
    {
        var sets = new[] { first, second, third }.Where(set => set.Length > 0).ToArray();
        var expected = AllStrings(string.Concat(sets), length).Count(text => sets.All(set => text.Any(set.Contains)));
        Assert.Equal(expected, PasswordGenerator.CountPasswords([.. sets.Select(set => set.Length)], length));
    }

    [Fact]
    public void Bits_follow_from_the_number_of_results()
    {
        Assert.Equal(20 * Math.Log2(26), PasswordGenerator.Bits(new GeneratorOptions { Capitals = false, Digits = false, Symbols = false }), 9);
        // 62^8 without the passwords that miss capitals, digits or small letters.
        var three = new GeneratorOptions { Length = 8, Symbols = false };
        var results = Math.Pow(62, 8) - 2 * Math.Pow(36, 8) - Math.Pow(52, 8) + 2 * Math.Pow(26, 8) + Math.Pow(10, 8);
        Assert.Equal(Math.Log2(results), PasswordGenerator.Bits(three), 9);
        // The rule that every kind must appear takes some away, most of all from short ones.
        Assert.True(PasswordGenerator.Bits(three) < 8 * Math.Log2(62) - 0.3);
        Assert.InRange(PasswordGenerator.Bits(new GeneratorOptions()), 20 * Math.Log2(74) - 0.2, 20 * Math.Log2(74));
        Assert.InRange(PasswordGenerator.Bits(new GeneratorOptions { Length = PasswordGenerator.MaxLength }), 64 * Math.Log2(74) - 0.001, 64 * Math.Log2(74));
        Assert.True(PasswordGenerator.Bits(new GeneratorOptions { EasyToRead = true }) < PasswordGenerator.Bits(new GeneratorOptions()));
    }

    // Words

    [Fact]
    public void A_phrase_has_the_words_the_separator_and_the_digit()
    {
        var digitAfter = new HashSet<int>();
        for (var i = 0; i < 500; i++)
        {
            var parts = PasswordGenerator.Create(Phrase).Split('-');
            Assert.Equal(6, parts.Length);
            digitAfter.Add(Array.FindIndex(parts, part => char.IsAsciiDigit(part[^1])));
            Assert.Single(string.Concat(parts), char.IsAsciiDigit);
            Assert.All(parts, part =>
            {
                Assert.True(char.IsAsciiLetterUpper(part[0]));
                Assert.Contains(part.TrimEnd([.. "0123456789"]).ToLowerInvariant(), RecoveryPhrase.AllWords);
            });
        }
        Assert.Equal(Enumerable.Range(0, 6), digitAfter.Order());
    }

    [Fact]
    public void Plain_words_stay_plain()
    {
        var phrase = PasswordGenerator.Create(Phrase with { WordCount = 12, Separator = " ", CapitaliseWords = false, AddDigit = false });
        Assert.Equal(12, phrase.Split(' ').Length);
        Assert.All(phrase.Split(' '), word => Assert.Contains(word, RecoveryPhrase.AllWords));
        Assert.All(PasswordGenerator.Create(Phrase with { Separator = "", CapitaliseWords = false, AddDigit = false }), c => Assert.True(char.IsAsciiLetterLower(c)));
    }

    [Fact]
    public void Words_are_drawn_from_the_whole_list() =>
        Assert.InRange(Enumerable.Range(0, 2000).SelectMany(_ => PasswordGenerator.Create(Phrase with { WordCount = 12, AddDigit = false, CapitaliseWords = false }).Split('-')).Distinct().Count(), 2040, 2048);

    // "a", "ab", "b" can run together: "a" and "b" look like "ab". The count may then be too low, but never too high.
    [Theory]
    [InlineData("-", true, true)]
    [InlineData("-", false, true)]
    [InlineData("-", false, false)]
    [InlineData("7", false, true)]
    [InlineData("77", true, true)]
    [InlineData("", true, true)]
    [InlineData("", true, false)]
    [InlineData("", false, true)]
    [InlineData("", false, false)]
    [InlineData("b", false, false)]
    [InlineData("b", true, true)]
    [InlineData("7b", false, true)]
    public void The_number_of_phrases_is_never_too_high(string separator, bool capitals, bool digit)
    {
        string[] words = ["a", "ab", "b", "cab"];
        for (var count = 1; count <= 4; count++)
        {
            var options = Phrase with { WordCount = count, Separator = separator, CapitaliseWords = capitals, AddDigit = digit };
            var results = new HashSet<string>();
            foreach (var chosen in Sequences(words, count))
                for (var position = 0; position < (digit ? count : 1); position++)
                    foreach (var number in digit ? "0123456789" : "0")
                        results.Add(PasswordGenerator.Join(chosen, options, position, number));

            var counted = PasswordGenerator.CountPhrases(words, options);
            var wordsShow = separator is "-" or "7" or "77" || separator.Length == 0 && capitals;
            if (wordsShow) Assert.Equal(results.Count, counted);
            else Assert.InRange((int)counted, 1, results.Count);
        }
    }

    [Fact]
    public void Bits_of_a_phrase_count_the_digit_and_its_place()
    {
        Assert.Equal(66, PasswordGenerator.Bits(Phrase with { AddDigit = false }));
        Assert.Equal(66 + Math.Log2(6 * 10), PasswordGenerator.Bits(Phrase), 9);
        Assert.Equal(132, PasswordGenerator.Bits(Phrase with { WordCount = 12, AddDigit = false, Separator = "", CapitaliseWords = true }));
        // Nothing shows where the words end.
        Assert.InRange(PasswordGenerator.Bits(Phrase with { AddDigit = false, Separator = "", CapitaliseWords = false }), 65, 65.99);
    }

    // Limits

    [Theory]
    [InlineData(PasswordGenerator.MinLength - 1)]
    [InlineData(PasswordGenerator.MaxLength + 1)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void A_length_outside_the_limits_is_refused(int length)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PasswordGenerator.Create(new GeneratorOptions { Length = length }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PasswordGenerator.Bits(new GeneratorOptions { Length = length }));
        // It means nothing for words.
        Assert.NotEmpty(PasswordGenerator.Create(Phrase with { Length = length }));
    }

    [Theory]
    [InlineData(PasswordGenerator.MinWords - 1)]
    [InlineData(PasswordGenerator.MaxWords + 1)]
    public void A_number_of_words_outside_the_limits_is_refused(int words)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PasswordGenerator.Create(Phrase with { WordCount = words }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PasswordGenerator.Bits(Phrase with { WordCount = words }));
        Assert.NotEmpty(PasswordGenerator.Create(new GeneratorOptions { WordCount = words }));
    }

    private static IEnumerable<string> AllStrings(string characters, int length) =>
        Sequences([.. characters.Select(c => c.ToString())], length).Select(parts => string.Concat(parts));

    private static IEnumerable<string[]> Sequences(string[] parts, int length) => length == 0
        ? [[]]
        : Sequences(parts, length - 1).SelectMany(start => parts.Select(part => (string[])[.. start, part]));
}
