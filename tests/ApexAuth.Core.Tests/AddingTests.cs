using Apex.Otp;

namespace ApexAuth.Core.Tests;

public sealed class AddingTests
{
    private const string Key = "JBSWY3DPEHPK3PXP";
    private const string Link = "otpauth://totp/GitHub:me?secret=JBSWY3DPEHPK3PXP&issuer=GitHub";

    private static AccountForm Form(string service = "GitHub", string name = "", string key = Key, OtpType type = OtpType.Totp, string period = "30", string counter = "0") =>
        AccountForm.ReadNew(service, name, key, type, OtpHash.Sha256, 8, period, counter);

    [Fact]
    public void A_filled_in_form_becomes_an_account()
    {
        var account = Form(" GitHub ", " me ", "jbsw y3dp ehpk 3pxp", period: "60").Account!;
        Assert.Equal(("GitHub", "me", OtpHash.Sha256, 8, 60), (account.Issuer, account.Name, account.Algorithm, account.Digits, account.Period));
        Assert.Equal("Hello!"u8, account.Secret.AsSpan(0, 6));
        Assert.Equal((5L, 30), (Form(type: OtpType.Hotp, counter: "5", period: "").Account!.Counter, Form(type: OtpType.Hotp).Account!.Period));
    }

    [Fact]
    public void Each_mistake_has_its_own_message()
    {
        Assert.Equal("Enter a service or account name.", Form("", " ").NameError);
        Assert.Equal("Enter the setup key from the service.", Form(key: " ").KeyError);
        Assert.StartsWith("Check the key.", Form(key: "not a key!").KeyError);
        Assert.StartsWith("The period must be 1 to 300", Form(period: "301").OptionsError);
        Assert.StartsWith("The period must be", Form(period: "-1").OptionsError);
        Assert.Equal("The counter must be a whole number.", Form(type: OtpType.Hotp, counter: "1.5").OptionsError);

        var all = Form("", "", "1", period: "x");
        Assert.True(all is { NameError: not null, KeyError: not null, OptionsError: not null, Account: null });
    }

    [Fact]
    public void An_empty_key_is_not_wrong_while_typing()
    {
        Assert.Null(AccountForm.FindKeyProblem(""));
        Assert.Null(AccountForm.FindKeyProblem(Key));
        Assert.NotNull(AccountForm.FindKeyProblem("0189"));
    }

    [Fact]
    public void Renaming_keeps_everything_else_and_leaves_the_original_alone()
    {
        var account = Form(type: OtpType.Hotp, counter: "9").Account!;
        Assert.NotNull(AccountForm.Rename(account, "", "").NameError);

        var renamed = AccountForm.Rename(account, "GitLab", "you").Account!;
        Assert.Equal(("GitLab", "you", account.Id, 9L, account.CreatedUtc), (renamed.Issuer, renamed.Name, renamed.Id, renamed.Counter, renamed.CreatedUtc));
        Assert.Equal("GitHub", account.Issuer);
        Assert.Equal(account.Secret, renamed.Secret);
        Assert.NotSame(account.Secret, renamed.Secret);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("hub", true)]
    [InlineData("ME git", true)]
    [InlineData("git lab", false)]
    public void Search_needs_every_word(string search, bool matches) =>
        Assert.Equal(matches, AccountSearch.Matches(new Account { Issuer = "GitHub", Name = "me@example.com" }, search));

    // Reading codes

    [Fact]
    public void Other_codes_on_the_screen_are_ignored_and_broken_ones_counted()
    {
        var round = new SetupScan().Read(["https://example.com", Link, "otpauth://totp/x"], AddSource.Screen);
        Assert.Equal("GitHub", Assert.Single(round.Accounts).Issuer);
        Assert.Equal((1, null), (round.LeftOut, round.Problem));
    }

    [Fact]
    public void Finding_nothing_says_what_to_try()
    {
        Assert.StartsWith("No QR code found on your screen.", new SetupScan().Read([], AddSource.Screen).Problem);
        Assert.StartsWith("No QR code found in that image.", new SetupScan().Read([], AddSource.Image).Problem);
        Assert.StartsWith("There's no QR code or setup link", new SetupScan().Read([], AddSource.Clipboard).Problem);
        Assert.NotNull(new SetupScan().Read(["https://example.com"], AddSource.Screen).Problem);
    }

    [Fact]
    public void Only_setup_links_are_taken_from_copied_text() =>
        Assert.Equal([Link, "OTPAUTH-MIGRATION://offline?data=x"], SetupScan.LinksIn($"Hello\r\n  {Link}\r\n{Link}\nOTPAUTH-MIGRATION://offline?data=x\nhttps://example.com"));

    [Fact]
    public void A_transfer_in_parts_asks_for_the_rest()
    {
        var accounts = Enumerable.Range(0, 40).Select(i => new Account { Issuer = $"Service {i}", Name = "someone@example.com", Secret = [.. Enumerable.Repeat((byte)i, 20)] }).ToList();
        var codes = GoogleMigration.Build(accounts, out _);
        Assert.True(codes.Count > 2);

        var scan = new SetupScan();
        Assert.Null(scan.Unfinished);
        for (var i = 0; i < codes.Count; i++)
        {
            Assert.NotEmpty(scan.Read([codes[i]], AddSource.Screen).Accounts);
            Assert.Equal(i + 1 < codes.Count ? (i + 1, codes.Count) : null, scan.Unfinished);
            // The same code again is no progress.
            scan.Read([codes[i]], AddSource.Screen);
            Assert.Equal(i + 1 < codes.Count ? (i + 1, codes.Count) : null, scan.Unfinished);
        }
    }
}
