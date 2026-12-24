using static ApexPass.Core.Tests.TestEntries;

namespace ApexPass.Core.Tests;

public sealed class EntryTests
{
    [Theory]
    [InlineData("me", "https://example.com", "me")]
    [InlineData("", "https://user:fake@Example.com:8443/login?a=b", "example.com")]
    [InlineData("", "example.com/login", "example.com")]
    [InlineData("", "not an address", "")]
    [InlineData("", null, "")]
    public void A_login_shows_its_user_or_its_first_website(string user, string? website, string expected) =>
        Assert.Equal(expected, Login().With(e => (e.User, e.Websites) = (user, website is null ? [] : [website, "second.example.com"])).Subtitle);

    [Theory]
    [InlineData("4111111111111111", "•••• 1111")]
    [InlineData("12345678", "•••• 5678")]
    [InlineData("1234567", "Test Person")]
    [InlineData("", "Test Person")]
    // Never expected, but nothing here may end up on the screen.
    [InlineData("not-a-real-password", "Test Person")]
    [InlineData("\0\0\0\0\0\0\0\0\0\0\0\0", "Test Person")]
    public void A_card_shows_its_last_four_digits_or_its_holder(string number, string expected) =>
        Assert.Equal(expected, Card().With(e => e.CardNumber = Utf8(number)).Subtitle);

    [Fact]
    public void A_note_shows_only_its_folder()
    {
        Assert.Equal("Home", Note().Subtitle);
        Assert.Equal("", Note().With(e => e.Folder = "").Subtitle);
    }

    [Theory]
    [InlineData("example.com", "example.com")]
    [InlineData("Example.com/Login", "example.com")]
    [InlineData("intranet", "intranet")]
    [InlineData("localhost:8080", "localhost")]
    [InlineData("192.168.1.1", "192.168.1.1")]
    [InlineData("[::1]:8443", "[::1]")]
    [InlineData("münchen.example", "münchen.example")]
    [InlineData("http://example.com", "example.com")]
    [InlineData("ftp://files.example.com", "files.example.com")]
    [InlineData("androidapp://com.example.app", "com.example.app")]
    [InlineData("example.com/login?next=https://example.org", "example.com")]
    [InlineData("file:///C:/router.html", "")]
    public void Anything_that_can_be_an_address_is_one(string website, string host)
    {
        Assert.True(WebAddress.IsValid(website));
        Assert.Equal(host, WebAddress.HostOf(website));
    }

    [Theory]
    [InlineData("")]
    [InlineData("my website")]
    [InlineData("https://")]
    [InlineData("foo://")]
    [InlineData("://example.com")]
    [InlineData("example.com:99999")]
    [InlineData("^https://.*")]
    [InlineData("...")]
    [InlineData("?")]
    [InlineData("exam\tple.com")]
    public void Anything_else_is_not(string website)
    {
        Assert.False(WebAddress.IsValid(website));
        Assert.Equal("", WebAddress.HostOf(website));
    }
}
