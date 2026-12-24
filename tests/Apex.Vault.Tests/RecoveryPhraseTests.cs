using System.Security.Cryptography;
using System.Text;

namespace Apex.Vault.Tests;

public sealed class RecoveryPhraseTests
{
    private const string Zeros = "abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about";

    // The published hash of english.txt in https://github.com/bitcoin/bips/tree/master/bip-0039.
    [Fact]
    public void The_word_list_is_the_official_one()
    {
        var file = Encoding.UTF8.GetBytes(string.Join('\n', RecoveryPhrase.WordList) + "\n");
        Assert.Equal("2F5EED53A4727B4BF8880D8F3F199EFC90E58503646D9FF8EFF3A2ED3B24DBDA", Convert.ToHexString(SHA256.HashData(file)));
        Assert.Equal(2048, RecoveryPhrase.WordList.Length);
    }

    [Fact]
    public void Apps_get_the_same_words_in_order_and_cannot_change_them()
    {
        Assert.Equal(RecoveryPhrase.WordList, RecoveryPhrase.AllWords);
        Assert.Equal(RecoveryPhrase.AllWords.Order(StringComparer.Ordinal), RecoveryPhrase.AllWords);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)RecoveryPhrase.AllWords)[0] = "x");
    }

    // Every 128-bit English case from https://github.com/trezor/python-mnemonic/blob/master/vectors.json.
    [Theory]
    [InlineData("00000000000000000000000000000000", Zeros)]
    [InlineData("7f7f7f7f7f7f7f7f7f7f7f7f7f7f7f7f", "legal winner thank year wave sausage worth useful legal winner thank yellow")]
    [InlineData("80808080808080808080808080808080", "letter advice cage absurd amount doctor acoustic avoid letter advice cage above")]
    [InlineData("ffffffffffffffffffffffffffffffff", "zoo zoo zoo zoo zoo zoo zoo zoo zoo zoo zoo wrong")]
    [InlineData("9e885d952ad362caeb4efe34a8e91bd2", "ozone drill grab fiber curtain grace pudding thank cruise elder eight picnic")]
    [InlineData("c0ba5a8e914111210f2bd131f3d5e08d", "scheme spot photo card baby mountain device kick cradle pact join borrow")]
    [InlineData("23db8160a31d3e0dca3688ed941adbf3", "cat swing flag economy stadium alone churn speed unique patch report train")]
    [InlineData("f30f8c1da665478f49b001d94c5fc452", "vessel ladder alter error federal sibling chat ability sun glass valve picture")]
    public void The_official_vectors_match_both_ways(string entropy, string words)
    {
        using var written = new RecoveryPhrase(Convert.FromHexString(entropy));
        Assert.Equal(words, string.Join(' ', written.Words));
        using var read = RecoveryPhrase.Parse(words);
        Assert.Equal(entropy, Convert.ToHexStringLower(read.CopyEntropy()));
    }

    [Fact]
    public void New_phrases_are_random_and_read_back()
    {
        var seen = new HashSet<string>();
        for (var i = 0; i < 500; i++)
        {
            using var phrase = RecoveryPhrase.Create();
            Assert.Equal(12, phrase.Words.Count);
            var text = string.Join(' ', phrase.Words);
            Assert.True(seen.Add(text));
            using var read = RecoveryPhrase.Parse(text);
            Assert.Equal(phrase.CopyEntropy(), read.CopyEntropy());
        }
    }

    [Theory]
    [InlineData("  CAT  Swing\tflag\r\neconomy stadium alone churn speed unique patch report train \n")]
    [InlineData("1. cat 2. swing 3. flag 4. economy 5. stadium 6. alone 7. churn 8. speed 9. unique 10. patch 11. report 12. train")]
    [InlineData("cat,swing,flag,economy,stadium,alone,churn,speed,unique,patch,report,train")]
    public void Case_and_whatever_stands_between_the_words_do_not_matter(string text)
    {
        using var phrase = RecoveryPhrase.Parse(text);
        Assert.Equal("23db8160a31d3e0dca3688ed941adbf3", Convert.ToHexStringLower(phrase.CopyEntropy()));
    }

    [Theory]
    [InlineData("", "Enter your 12 words.")]
    [InlineData(" 1. 2. ", "Enter your 12 words.")]
    [InlineData("abandon about", "Your phrase has 12 words, but this has 2.")]
    [InlineData(Zeros + " about", "Your phrase has 12 words, but this has 13.")]
    [InlineData("abandon abandn abandon", "Word 2 isn't on the word list. Check its spelling.")]
    [InlineData("äbandon", "Word 1 isn't on the word list. Check its spelling.")]
    public void Mistakes_say_what_to_fix(string text, string message) =>
        Assert.Equal(message, Assert.Throws<FormatException>(() => RecoveryPhrase.Parse(text)).Message);

    [Fact]
    public void A_wrong_checksum_is_refused()
    {
        // Only 1 in 16 last words fits the other eleven.
        var start = Zeros[..Zeros.LastIndexOf(' ')];
        var accepted = RecoveryPhrase.WordList.Count(word =>
        {
            try
            {
                RecoveryPhrase.Parse($"{start} {word}").Dispose();
                return true;
            }
            catch (FormatException ex)
            {
                Assert.Equal("These words don't fit together. Check each word and the order.", ex.Message);
                return false;
            }
        });
        Assert.Equal(128, accepted);
    }

    [Fact]
    public void Disposing_clears_the_phrase_and_blocks_its_use()
    {
        var entropy = Convert.FromHexString("23db8160a31d3e0dca3688ed941adbf3");
        var phrase = new RecoveryPhrase(entropy);
        var words = phrase.Words;
        phrase.Dispose();
        Assert.All(entropy, b => Assert.Equal(0, b));
        Assert.All(words, Assert.Null);
        // All zeroes would be a valid phrase, so a cleared one must not pass for it.
        Assert.Throws<ObjectDisposedException>(() => phrase.Words);
        Assert.Throws<ObjectDisposedException>(() => phrase.CopyEntropy());
        phrase.Dispose();
    }
}
