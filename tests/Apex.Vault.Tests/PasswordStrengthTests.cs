using System.Diagnostics;

namespace Apex.Vault.Tests;

public sealed class PasswordStrengthTests
{
    private const string RandomWords = """
        lamp frog tiny copper velvet anchor biscuit canyon dagger elbow fabric gravel hammock igloo jigsaw kettle lantern
        meadow napkin oyster paddle quarry ribbon saddle thimble umbrella violet walnut yonder zipper cactus drizzle
        embark flannel goblet harvest insect jungle kayak lobster mitten nugget otter pebble quiver raisin stubble tunnel
        unpack vintage wobble yogurt acorn bramble clover dented easel funnel
        """;

    [Theory]
    [InlineData("aaaaaaaaaa")]
    [InlineData("1234567890")]
    [InlineData("0987654321")]
    [InlineData("password12")]
    [InlineData("qwertyuiop")]
    [InlineData("poiuytrewq")]
    [InlineData("qwertzuiop")]
    [InlineData("abcdefghij")]
    [InlineData("ABCDEFGHIJ")]
    [InlineData("Password123!")]
    [InlineData("P@ssw0rd2024!")]
    [InlineData("passwordpassword")]
    [InlineData("abcabcabcabcabc")]
    [InlineData("abababababababab")]
    [InlineData("1qaz2wsx3edc")]
    [InlineData("q1w2e3r4t5")]
    [InlineData("iloveyou1999")]
    [InlineData("24.12.1998")]
    [InlineData("19981224199812")]
    [InlineData("Summer2024!!")]
    [InlineData("monkeydragon")]
    [InlineData("Schatz2010")]
    [InlineData("refrigerator")]
    [InlineData("8301749265")]
    [InlineData("!!!!!!!!!!!!")]
    [InlineData("          ")]
    public void RatesGuessablePasswordsWeak(string password)
    {
        var result = PasswordStrength.Evaluate(password);
        Assert.True(result.Level == StrengthLevel.Weak, $"{password}: {result}");
    }

    // The app asks for Good. One name with the usual extras must not get there.
    [Theory]
    [InlineData("Charlotte1!")]
    [InlineData("Stephanie1!")]
    [InlineData("Tottenham1!")]
    [InlineData("Innsbruck1!")]
    [InlineData("Salzburg2024")]
    [InlineData("Alexander123!")]
    [InlineData("Wolfgang2024!")]
    public void RatesOneNameWithExtrasBelowGood(string password)
    {
        var result = PasswordStrength.Evaluate(password);
        Assert.True(result.Level < StrengthLevel.Good, $"{password}: {result}");
    }

    [Theory]
    [InlineData("correct horse battery staple")]
    [InlineData("Xk7#pQz2vLm9")]
    [InlineData("vR8$wq!2Lz")]
    [InlineData("cat dog sun map")]
    [InlineData("plum tractor nine")]
    [InlineData("kqzvxwjrtmplqwsx")]
    public void RatesUnpredictablePasswordsGoodOrBetter(string password)
    {
        var result = PasswordStrength.Evaluate(password);
        Assert.True(result.Level >= StrengthLevel.Good, $"{password}: {result}");
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("-")]
    [InlineData(".")]
    public void RatesRandomPassphrasesGoodOrBetter(string separator)
    {
        var words = RandomWords.Split((char[])[' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var random = new Random(11);
        for (var i = 0; i < 300; i++)
        {
            var phrase = string.Join(separator, random.GetItems(words, 40).Distinct().Take(4 + i % 2));
            var result = PasswordStrength.Evaluate(phrase);
            Assert.True(result.Level >= StrengthLevel.Good, $"{phrase}: {result}");
        }
    }

    [Fact]
    public void RatesRandomCharactersFairOrBetter()
    {
        var random = new Random(5);
        var characters = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789!#$%&*+-=?@".ToCharArray();
        for (var i = 0; i < 500; i++)
        {
            var ten = PasswordStrength.Evaluate(new string(random.GetItems(characters, 10)));
            var sixteen = PasswordStrength.Evaluate(new string(random.GetItems(characters, 16)));
            Assert.True(ten.Level >= StrengthLevel.Fair, ten.ToString());
            Assert.True(sixteen.Level == StrengthLevel.Strong, sixteen.ToString());
        }
    }

    [Fact]
    public void RequiresTheVaultMinimum()
    {
        var almost = "Xk7#pQz2vLm9"[..(IVault.MinPasswordLength - 1)];
        Assert.Equal(StrengthLevel.TooShort, PasswordStrength.Evaluate(almost).Level);
        Assert.Equal("Use at least 10 characters.", PasswordStrength.Evaluate("").Hint);
        Assert.Equal(0, PasswordStrength.Evaluate("").Bits);
        Assert.NotEqual(StrengthLevel.TooShort, PasswordStrength.Evaluate(almost + "!").Level);
    }

    [Theory]
    [InlineData("password12", "Avoid common words and passwords.")]
    [InlineData("aaaaaaaaaa", "Avoid repeating the same characters.")]
    [InlineData("abcdefghij", "Avoid sequences like abc or 123.")]
    [InlineData("poiuytrewq", "Avoid keyboard patterns like qwerty.")]
    [InlineData("24.12.1998", "Avoid dates and years.")]
    [InlineData("refrigerator", "Make it longer by adding a few unrelated words.")]
    public void HintsAtTheMainProblem(string password, string hint) =>
        Assert.Equal(hint, PasswordStrength.Evaluate(password).Hint);

    [Fact]
    public void NeverThrows()
    {
        var random = new Random(3);
        string?[] edges = [null, "\ud800", "\udc00\ud800aaaaaaaaaa", new string('\0', 20), new string('x', 100_000), "İıſK\u0130\u0130\u0130\u0130\u0130\u0130", "日本語日本語日本語日本語"];
        foreach (var edge in edges) Check(edge!);
        for (var i = 0; i < 3000; i++)
        {
            var range = random.Next(3) switch { 0 => 0x80, 1 => 0x250, _ => 0x10000 };
            Check(new string(Enumerable.Range(0, random.Next(40)).Select(_ => (char)random.Next(range)).ToArray()));
        }

        static void Check(string password)
        {
            var result = PasswordStrength.Evaluate(password);
            Assert.True(double.IsFinite(result.Bits) && result.Bits >= 0);
            Assert.EndsWith(".", result.Hint);
        }
    }

    [Fact]
    public void IsFastEnoughForEveryKeystroke()
    {
        var password = string.Concat(Enumerable.Repeat("correcthorsebatterystaple", 8));
        PasswordStrength.Evaluate(password);
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 20; i++) PasswordStrength.Evaluate(password);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), watch.Elapsed.ToString());
    }

    [Theory]
    [InlineData(0, StrengthLevel.Weak)]
    [InlineData(34.9, StrengthLevel.Weak)]
    [InlineData(35, StrengthLevel.Fair)]
    [InlineData(45, StrengthLevel.Good)]
    [InlineData(65, StrengthLevel.Strong)]
    [InlineData(300, StrengthLevel.Strong)]
    public void Known_bits_give_the_same_levels(double bits, StrengthLevel level) => Assert.Equal(level, PasswordStrength.LevelFor(bits));
}
