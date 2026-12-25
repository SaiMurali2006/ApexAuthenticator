using System.Numerics;
using System.Security.Cryptography;
using Apex.Vault;

namespace ApexPass.Core;

public sealed record GeneratorOptions
{
    public bool Words { get; init; }

    public int Length { get; init; } = 20;
    public bool Capitals { get; init; } = true;
    public bool Digits { get; init; } = true;
    public bool Symbols { get; init; } = true;
    // Leaves out characters that look alike, such as l, I, 1, O and 0.
    public bool EasyToRead { get; init; }

    public int WordCount { get; init; } = 6;
    public string Separator { get; init; } = "-";
    public bool CapitaliseWords { get; init; } = true;
    public bool AddDigit { get; init; } = true;
}

public static class PasswordGenerator
{
    public const int MinLength = 8, MaxLength = 64, MinWords = 4, MaxWords = 12;

    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const string Digits = "0123456789";
    // Websites rarely refuse these. Quotes, brackets, slashes and spaces cause trouble more often.
    private const string Symbols = "!#$%&*+-=?@_";
    private const string LookAlikes = "Il1Oo0";

    public static string Create(GeneratorOptions options)
    {
        Check(options);
        return options.Words ? DrawPhrase(options) : DrawPassword(CharacterSets(options), options.Length);
    }

    // How hard the result is to guess, from the number of possible results. Every one of them is equally likely.
    public static double Bits(GeneratorOptions options)
    {
        Check(options);
        var count = options.Words
            ? CountPhrases(RecoveryPhrase.AllWords, options)
            : CountPasswords([.. CharacterSets(options).Select(set => set.Length)], options.Length);
        // The first 64 bits are plenty for a double, and a power of two stays exact.
        var rest = (int)Math.Max(0, count.GetBitLength() - 64);
        return Math.Log2((double)(count >> rest)) + rest;
    }

    private static void Check(GeneratorOptions options)
    {
        var (value, min, max) = options.Words ? (options.WordCount, MinWords, MaxWords) : (options.Length, MinLength, MaxLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(value, min, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, max, nameof(options));
    }

    internal static string[] CharacterSets(GeneratorOptions options)
    {
        var sets = new List<string> { Letters };
        if (options.Capitals) sets.Add(Letters.ToUpperInvariant());
        if (options.Digits) sets.Add(Digits);
        if (options.Symbols) sets.Add(Symbols);
        return [.. sets.Select(set => Readable(set, options))];
    }

    private static string Readable(string set, GeneratorOptions options) =>
        options.EasyToRead ? string.Concat(set.Where(c => !LookAlikes.Contains(c))) : set;

    // Draws whole passwords until one has a character of every set. Placing one of each first and filling up the rest
    // would make some passwords more likely than others.
    internal static string DrawPassword(string[] sets, int length)
    {
        ReadOnlySpan<char> all = string.Concat(sets);
        Span<char> buffer = stackalloc char[MaxLength];
        var password = buffer[..length];
        do RandomNumberGenerator.GetItems(all, password);
        while (!HasEverySet(password, sets));

        var result = new string(password);
        password.Clear();
        return result;
    }

    private static bool HasEverySet(ReadOnlySpan<char> password, string[] sets)
    {
        foreach (var set in sets)
            if (!password.ContainsAny(set)) return false;
        return true;
    }

    // Inclusion and exclusion: everything, minus what misses one set, plus what misses two, and so on.
    internal static BigInteger CountPasswords(int[] sets, int length)
    {
        var count = BigInteger.Zero;
        for (var missing = 0; missing < 1 << sets.Length; missing++)
        {
            var left = sets.Where((_, set) => (missing >> set & 1) == 0).Sum();
            var passwords = BigInteger.Pow(left, length);
            count += int.IsEvenInteger(BitOperations.PopCount((uint)missing)) ? passwords : -passwords;
        }
        return count;
    }

    private static string DrawPhrase(GeneratorOptions options)
    {
        var words = new string[options.WordCount];
        for (var i = 0; i < words.Length; i++) words[i] = RecoveryPhrase.AllWords[RandomNumberGenerator.GetInt32(RecoveryPhrase.AllWords.Count)];

        var digits = Readable(Digits, options);
        return Join(words, options, RandomNumberGenerator.GetInt32(words.Length), digits[RandomNumberGenerator.GetInt32(digits.Length)]);
    }

    // The digit, if wanted, comes right after the word at `digitAfter`.
    internal static string Join(string[] words, GeneratorOptions options, int digitAfter, char digit)
    {
        var length = words.Sum(word => word.Length) + options.Separator.Length * (words.Length - 1) + (options.AddDigit ? 1 : 0);
        return string.Create(length, (words, options, digitAfter, digit), static (text, parts) =>
        {
            for (var i = 0; i < parts.words.Length; i++)
            {
                if (i > 0) Write(ref text, parts.options.Separator);
                var start = text;
                Write(ref text, parts.words[i]);
                if (parts.options.CapitaliseWords) start[0] = char.ToUpperInvariant(start[0]);
                if (parts.options.AddDigit && i == parts.digitAfter) Write(ref text, [parts.digit]);
            }
        });

        static void Write(ref Span<char> text, scoped ReadOnlySpan<char> part)
        {
            part.CopyTo(text);
            text = text[part.Length..];
        }
    }

    // `words` is sorted, as the real list is.
    internal static BigInteger CountPhrases(IReadOnlyList<string> words, GeneratorOptions options)
    {
        var wordsShow = !options.Separator.Any(char.IsAsciiLetter) && (options.Separator.Length > 0 || options.CapitaliseWords);
        // When nothing shows where a word ends, different words can give the same phrase: "car" and "pet", or "carpet".
        // That can't happen among words that don't start another word, so only those count. In a sorted list the longer word comes right after.
        var usable = wordsShow ? words.Count : words.Where((word, i) => i + 1 == words.Count || !words[i + 1].StartsWith(word, StringComparison.Ordinal)).Count();

        var count = BigInteger.Pow(usable, options.WordCount);
        return options.AddDigit ? count * options.WordCount * Readable(Digits, options).Length : count;
    }
}
