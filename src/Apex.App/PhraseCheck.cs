using System.Security.Cryptography;
using Apex.Vault;

namespace Apex.App;

// A new recovery phrase only counts after a few of its words were typed back, so nobody relies on words they never wrote down.
public static class PhraseCheck
{
    private const int Count = 3;

    // Which words to ask for, counted from 0, in order.
    public static IReadOnlyCollection<int> PickWords()
    {
        var picked = new SortedSet<int>();
        while (picked.Count < Count) picked.Add(RandomNumberGenerator.GetInt32(RecoveryPhrase.WordCount));
        return picked;
    }

    public static bool Matches(RecoveryPhrase phrase, int index, string typed) =>
        typed.AsSpan().Trim().Equals(phrase.Words[index], StringComparison.OrdinalIgnoreCase);
}
