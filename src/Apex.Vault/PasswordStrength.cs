using System.Globalization;

namespace Apex.Vault;

public enum StrengthLevel { TooShort, Weak, Fair, Good, Strong }

public readonly record struct StrengthResult(StrengthLevel Level, double Bits, string Hint);

// Offline estimate; penalises repeats, sequences, keyboard runs and common passwords.
public static class PasswordStrength
{
    // Bounds the work per keystroke. Anything this long is judged by its start.
    private const int MaxLength = 128;

    private const double FairBits = 35;
    private const double GoodBits = 45;
    private const double StrongBits = 65;

    private enum Pattern { None, Common, Repeat, Sequence, Keyboard, Date }

    private readonly record struct Step(double Bits, int Start, Pattern Pattern);

    private static readonly string[] KeyboardRows =
    [
        "1234567890", "qwertyuiop", "qwertzuiop", "azertyuiop", "asdfghjkl", "qsdfghjklm", "zxcvbnm", "yxcvbnm", "wxcvbn",
        "1qaz", "2wsx", "3edc", "4rfv", "5tgb", "6yhn", "7ujm", "1qay", "!@#$%^&*()", "!\"§$%&/()=",
    ];

    private static readonly string[] DateFormats =
    [
        "ddMMyyyy", "MMddyyyy", "yyyyMMdd", "ddMMyy", "MMddyy", "yyMMdd",
        "dd.MM.yyyy", "dd.MM.yy", "dd/MM/yyyy", "MM/dd/yyyy", "dd/MM/yy", "MM/dd/yy", "dd-MM-yyyy", "yyyy-MM-dd",
    ];

    private const string CommonLetterPairs =
        "th he in er an re nd at on nt ha es st en ed to it ou ea hi is or ti as te et ng of al de se le sa si ar ve ra ld ur "
        + "ch sh ie ei ic il io li el ll la lo me ma ne ni no om em am ro ri rs rt ta tr us un ut ue ec ce co ca ct ge ho "
        + "ir id im ee oo ow op ol os pe pl po pa pr so su sp ss tt be ba bl bo br da di do fo fi fr ga gr ke wa we wh wi wo "
        + "ay ey ly ry ck ab ac ad ag ap av ak ai au ev ef ep ex ig iv mo mi mp nc ns ot ov rd rn sc ul um up ts gh ht";

    public static StrengthResult Evaluate(string password)
    {
        password ??= "";
        var steps = FindCheapestGuess(password.AsSpan(0, Math.Min(password.Length, MaxLength)));
        var bits = steps[^1].Bits;
        var level = password.Length < IVault.MinPasswordLength ? StrengthLevel.TooShort
            : LevelFor(bits);
        return new StrengthResult(level, bits, HintFor(level, steps));
    }

    // Also for something whose number of possibilities is known, such as a generated password.
    public static StrengthLevel LevelFor(double bits) => bits switch
    {
        < FairBits => StrengthLevel.Weak,
        < GoodBits => StrengthLevel.Fair,
        < StrongBits => StrengthLevel.Good,
        _ => StrengthLevel.Strong
    };

    // steps[i] is the cheapest way an attacker could guess the first i characters, as a chain of single characters and patterns.
    private static Step[] FindCheapestGuess(ReadOnlySpan<char> text)
    {
        var steps = new Step[text.Length + 1];
        Array.Fill(steps, new Step(double.PositiveInfinity, 0, Pattern.None));
        steps[0] = default;

        // Kept off the heap and wiped, because it is a copy of the password.
        Span<char> lowerBuffer = stackalloc char[MaxLength];
        var lower = lowerBuffer[..text.Length];
        for (var i = 0; i < text.Length; i++) lower[i] = char.ToLowerInvariant(text[i]);

        var characterBits = Math.Log2(CharacterPool(text));
        for (var start = 0; start < text.Length; start++)
        {
            Try(1, SingleCharacterBits(text, start, characterBits), Pattern.None);

            for (var length = SequenceLength(text, start); length >= 3; length--)
                Try(length, Math.Min(characterBits, 5) + Math.Log2(length), Pattern.Sequence);

            for (var length = RepeatLength(lower, start); length >= 3; length--)
                Try(length, Math.Log2(start) + Math.Log2(length) + 1, Pattern.Repeat);

            foreach (var row in KeyboardRows)
                for (var length = KeyboardLength(lower[start..], row); length >= 3; length--)
                    Try(length, 7 + Math.Log2(length), Pattern.Keyboard);

            foreach (var word in CommonPasswords.Words)
                if (MatchCommon(text[start..], word, out var variationBits))
                    Try(word.Length, 8 + variationBits, Pattern.Common);

            foreach (var length in (ReadOnlySpan<int>)[4, 6, 8, 10])
                if (start + length <= text.Length && IsDate(text.Slice(start, length)))
                    Try(length, length == 4 ? 7 : 15, Pattern.Date);

            // Real words are far easier to guess than random letters, and mostly consist of common letter pairs.
            var capitalBits = char.IsAsciiLetterUpper(text[start]) ? 1 : 0;
            var wordRun = WordRunLength(text[start..]);
            var wholeWord = start == 0 || !char.IsAsciiLetter(text[start - 1]);
            var commonPairs = 0;
            for (var length = 2; length <= wordRun; length++)
            {
                if (IsCommonPair(lower[start + length - 2], lower[start + length - 1])) commonPairs++;
                // Three letters are too few to judge unless they stand alone.
                var likely = length switch
                {
                    2 => false,
                    3 => wholeWord && wordRun == 3 && commonPairs > 0,
                    < 6 => commonPairs * 3 >= (length - 1) * 2,
                    // Names and foreign words have fewer common pairs than English ones.
                    _ => commonPairs * 2 >= length - 1,
                };
                if (likely)
                    Try(length, Math.Max(8 + 0.9 * length, 2.6 * length) + capitalBits, Pattern.None);
            }

            void Try(int length, double bits, Pattern pattern)
            {
                var total = steps[start].Bits + bits;
                if (total < steps[start + length].Bits) steps[start + length] = new Step(total, start, pattern);
            }
        }
        lower.Clear();
        return steps;
    }

    private static int CharacterPool(ReadOnlySpan<char> text)
    {
        bool lower = false, upper = false, digit = false, symbol = false, other = false;
        foreach (var c in text)
        {
            if (char.IsAsciiLetterLower(c)) lower = true;
            else if (char.IsAsciiLetterUpper(c)) upper = true;
            else if (char.IsAsciiDigit(c)) digit = true;
            else if (char.IsAscii(c)) symbol = true;
            else other = true;
        }
        return Math.Max(1, (lower ? 26 : 0) + (upper ? 26 : 0) + (digit ? 10 : 0) + (symbol ? 33 : 0) + (other ? 100 : 0));
    }

    // A character that was used before is a cheaper guess, and a repeated separator is nearly free.
    private static double SingleCharacterBits(ReadOnlySpan<char> text, int index, double characterBits)
    {
        var before = text[..index];
        if (!before.Contains(text[index])) return characterBits;
        if (!char.IsLetterOrDigit(text[index])) return 1;

        var distinct = 0;
        for (var i = 0; i < index; i++)
            if (!before[..i].Contains(before[i])) distinct++;
        return Math.Min(characterBits, 1 + Math.Log2(distinct));
    }

    // abc, 321
    private static int SequenceLength(ReadOnlySpan<char> text, int start)
    {
        if (start + 1 >= text.Length || !char.IsLetterOrDigit(text[start])) return 0;
        var step = text[start + 1] - text[start];
        if (step is not (1 or -1)) return 0;
        var end = start + 2;
        while (end < text.Length && text[end] - text[end - 1] == step) end++;
        return end - start;
    }

    // Longest copy of something that began earlier, which covers "aaaa", "abcabc" and "word1word1" alike.
    private static int RepeatLength(ReadOnlySpan<char> lower, int start)
    {
        var best = 0;
        for (var from = 0; from < start; from++)
            best = Math.Max(best, lower[from..].CommonPrefixLength(lower[start..]));
        return best;
    }

    // Longest run along the row, in either direction.
    private static int KeyboardLength(ReadOnlySpan<char> lower, string row)
    {
        var key = row.IndexOf(lower[0]);
        if (key < 0) return 0;

        var forward = row.AsSpan(key).CommonPrefixLength(lower);
        var backward = 1;
        while (backward < lower.Length && backward <= key && row[key - backward] == lower[backward]) backward++;
        return Math.Max(forward, backward);
    }

    private static bool MatchCommon(ReadOnlySpan<char> text, string word, out int variationBits)
    {
        variationBits = 0;
        if (word.Length > text.Length) return false;
        bool capital = false, substitute = false;
        for (var i = 0; i < word.Length; i++)
        {
            var c = text[i];
            if (c == word[i]) continue;
            if (char.ToLowerInvariant(c) == word[i]) capital = true;
            else if (IsSubstitute(c, word[i])) substitute = true;
            else return false;
        }
        variationBits = (capital ? 1 : 0) + (substitute ? 1 : 0);
        return true;
    }

    private static bool IsSubstitute(char typed, char letter) => letter switch
    {
        'a' => typed is '@' or '4',
        'b' => typed is '8',
        'e' => typed is '3',
        'g' => typed is '9',
        'i' => typed is '1' or '!',
        'l' => typed is '1',
        'o' => typed is '0',
        's' => typed is '$' or '5',
        't' => typed is '7' or '+',
        _ => false,
    };

    private static bool IsDate(ReadOnlySpan<char> text) => text.Length == 4
        ? (text.StartsWith("19") || text.StartsWith("20")) && char.IsAsciiDigit(text[2]) && char.IsAsciiDigit(text[3])
        : char.IsAsciiDigit(text[0]) && DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    // Letters of one case, optionally starting with a capital.
    private static int WordRunLength(ReadOnlySpan<char> text)
    {
        if (!char.IsAsciiLetter(text[0])) return 0;
        var upper = text.Length > 1 && char.IsAsciiLetterUpper(text[0]) && char.IsAsciiLetterUpper(text[1]);
        var length = 1;
        while (length < text.Length && (upper ? char.IsAsciiLetterUpper(text[length]) : char.IsAsciiLetterLower(text[length]))) length++;
        return length;
    }

    private static bool IsCommonPair(char first, char second)
    {
        for (var i = 0; i < CommonLetterPairs.Length; i += 3)
            if (CommonLetterPairs[i] == first && CommonLetterPairs[i + 1] == second) return true;
        return false;
    }

    private static string HintFor(StrengthLevel level, Step[] steps)
    {
        switch (level)
        {
            case StrengthLevel.TooShort: return $"Use at least {IVault.MinPasswordLength} characters.";
            case StrengthLevel.Good: return "Add another word to make it even stronger.";
            case StrengthLevel.Strong: return "This password is hard to guess.";
        }

        var covered = new int[Enum.GetValues<Pattern>().Length];
        for (var end = steps.Length - 1; end > 0; end = steps[end].Start) covered[(int)steps[end].Pattern] += end - steps[end].Start;
        covered[(int)Pattern.None] = 0;
        return (Pattern)Array.IndexOf(covered, covered.Max()) switch
        {
            Pattern.Common => "Avoid common words and passwords.",
            Pattern.Repeat => "Avoid repeating the same characters.",
            Pattern.Sequence => "Avoid sequences like abc or 123.",
            Pattern.Keyboard => "Avoid keyboard patterns like qwerty.",
            Pattern.Date => "Avoid dates and years.",
            _ => "Make it longer by adding a few unrelated words.",
        };
    }
}
