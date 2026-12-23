using Apex.Vault;

namespace Apex.App.Tests;

public sealed class UserTextTests
{
    // An exception from outside could carry a path or a secret, so only our own wording is ever shown.
    [Fact]
    public void Only_our_own_messages_reach_the_user()
    {
        const string secret = "secret-7f3a";
        Exception[] foreign =
        [
            new(secret), new InvalidOperationException(secret), new ArgumentException(secret), new FormatException(secret),
            new UnauthorizedAccessException(secret), new OutOfMemoryException(secret), new IOException(secret, unchecked((int)0x80070020)),
            new FileNotFoundException(secret), new DirectoryNotFoundException(secret), new PathTooLongException(secret)
        ];
        Assert.All(foreign, ex => Assert.DoesNotContain(secret, UserText.Describe(ex)));
        Assert.Equal("That password isn't right.", UserText.Describe(new WrongPasswordException()));
        Assert.Equal("Choose another name.", UserText.Describe(new IOException("Choose another name.")));
    }

    [Theory]
    [InlineData(0, 0, "There was nothing to add.")]
    [InlineData(0, 1, "That note is already in your list.")]
    [InlineData(0, 3, "Those notes are already in your list.")]
    [InlineData(1, 0, "Note added.")]
    [InlineData(4, 0, "4 notes added.")]
    [InlineData(4, 2, "4 added, 2 already in your list.")]
    public void An_import_is_summed_up(int added, int skipped, string expected) =>
        Assert.Equal(expected, UserText.Describe(new ImportResult(added, skipped), "note"));
}
