using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Apex.Vault;

// 128 random bits written as 12 BIP-39 words. Opens a vault or backup file that was given this phrase; it holds no accounts itself.
// The words point into the shared word list, so clearing the array leaves no copy of the phrase behind.
public sealed partial class RecoveryPhrase : IDisposable
{
    public const int WordCount = 12;

    private const int EntropySize = 16;
    private const int WordBits = 11;
    private const int ChecksumBits = 4;
    private const int WordMask = (1 << WordBits) - 1;

    internal static readonly string[] WordList = ReadWordList();
    // All 2048 words in alphabetical order, for passphrases.
    public static IReadOnlyList<string> AllWords { get; } = Array.AsReadOnly(WordList);
    private static readonly Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> Positions = WordList
        .Select((word, position) => (word, position))
        .ToDictionary(x => x.word, x => x.position, StringComparer.OrdinalIgnoreCase)
        .GetAlternateLookup<ReadOnlySpan<char>>();

    private readonly byte[] _entropy;
    private readonly string[] _words = new string[WordCount];
    private bool _disposed;

    // Takes over the array and zeroes it later.
    internal RecoveryPhrase(byte[] entropy)
    {
        if (entropy.Length != EntropySize) throw new ArgumentException("A phrase of 12 words holds 16 bytes.");
        _entropy = entropy;
        var bits = BinaryPrimitives.ReadUInt128BigEndian(entropy);
        for (var i = 0; i < WordCount - 1; i++) _words[i] = WordList[(int)(bits >> (128 - WordBits * (i + 1))) & WordMask];
        _words[^1] = WordList[((int)bits << ChecksumBits | Checksum(entropy)) & WordMask];
    }

    public static RecoveryPhrase Create() => new(RandomNumberGenerator.GetBytes(EntropySize));

    // Accepts any case and anything between the words. Throws FormatException with a message for the user.
    public static RecoveryPhrase Parse(string text)
    {
        UInt128 bits = 0;
        var checksum = 0;
        var count = 0;
        foreach (var match in LetterRuns().EnumerateMatches(text))
        {
            count++;
            if (!Positions.TryGetValue(text.AsSpan(match.Index, match.Length), out var position))
                throw new FormatException($"Word {count} isn't on the word list. Check its spelling.");

            if (count < WordCount)
            {
                bits = bits << WordBits | (uint)position;
            }
            else
            {
                bits = bits << (WordBits - ChecksumBits) | (uint)(position >> ChecksumBits);
                checksum = position & ((1 << ChecksumBits) - 1);
            }
        }

        if (count == 0) throw new FormatException($"Enter your {WordCount} words.");
        if (count != WordCount) throw new FormatException($"Your phrase has {WordCount} words, but this has {count}.");

        var entropy = new byte[EntropySize];
        BinaryPrimitives.WriteUInt128BigEndian(entropy, bits);
        if (Checksum(entropy) == checksum) return new RecoveryPhrase(entropy);
        CryptographicOperations.ZeroMemory(entropy);
        throw new FormatException("These words don't fit together. Check each word and the order.");
    }

    public IReadOnlyList<string> Words
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _words;
        }
    }

    // The caller zeroes the copy. Locked, because closing a dialog clears the phrase while a key may be being made from it on another thread,
    // and a key made from zeroes would open for anyone.
    internal byte[] CopyEntropy()
    {
        lock (_entropy)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _entropy.ToArray();
        }
    }

    public void Dispose()
    {
        lock (_entropy)
        {
            _disposed = true;
            CryptographicOperations.ZeroMemory(_entropy);
            Array.Clear(_words);
        }
    }

    private static int Checksum(ReadOnlySpan<byte> entropy)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(entropy, hash);
        var checksum = hash[0] >> (8 - ChecksumBits);
        CryptographicOperations.ZeroMemory(hash);
        return checksum;
    }

    private static string[] ReadWordList()
    {
        using var stream = typeof(RecoveryPhrase).Assembly.GetManifestResourceStream("Bip39English.txt")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
    }

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex LetterRuns();
}
