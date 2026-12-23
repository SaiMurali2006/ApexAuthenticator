using Apex.Design;
using Apex.Vault;

namespace Apex.App.Tests;

public sealed class AppSessionTests
{
    private const string Right = FakeVault.RightPassword;

    // The least a system's shell has to be.
    private sealed class Shell(FakeVault vault) : AppSession(new AppIdentity("ApexSessionTest", "#7C73FF", "things", "thing"), vault), IQuickUnlockDevice
    {
        public List<string> Events { get; } = [];
        public List<string> Toasts { get; } = [];
        public bool Visible { get; set; } = true;
        public byte[]? Signature { get; set; }
        // What the last caller of SignAsync or EnrollAsync got.
        public byte[]? HandedOut { get; private set; }
        public Action? WhileAsking { get; set; }
        public string TypedPassword { get; set; } = Right;
        public int PasswordQuestions { get; private set; }

        public override IQuickUnlockDevice Device => this;
        public override void ShowLock() => Events.Add("lock screen");
        public override void ShowHome() => Events.Add("home");
        protected override bool IsWindowVisible => Visible;
        protected override void ShowToast(string message, ToastKind kind) => Toasts.Add(message);
        protected override void CloseDialog() => Events.Add("dialog closed");
        protected override void ClearClipboardIfOurs() => Events.Add($"clipboard cleared, vault {Vault.State}");

        protected override async Task<bool> AskPasswordAsync(string title, string message, string confirmText, Func<string, Task<string?>> check)
        {
            PasswordQuestions++;
            var error = await check(TypedPassword);
            WhileAsking?.Invoke();
            return error is null;
        }

        public string Name => "Test Key";
        public Task<bool> IsAvailableAsync() => Task.FromResult(true);
        public Task<byte[]?> EnrollAsync(byte[] challenge) => SignAsync(challenge);
        public Task<byte[]?> SignAsync(byte[] challenge)
        {
            WhileAsking?.Invoke();
            return Task.FromResult(HandedOut = Signature?.ToArray());
        }
        public Task RemoveAsync()
        {
            Events.Add("device removed");
            return Task.CompletedTask;
        }

        public void Open() => ShowHeldToast();
        public void Quit() => Closing = true;
        public bool Recover() => TryRecover();
    }

    private readonly FakeVault _vault = new();
    private readonly Shell _shell;

    public AppSessionTests() => _shell = new Shell(_vault);

    [Fact]
    public void Locking_wipes_the_vault_before_anything_else()
    {
        _shell.LockVault();
        Assert.Equal(["clipboard cleared, vault Locked", "dialog closed", "lock screen"], _shell.Events);
    }

    [Fact]
    public void Nothing_shows_once_the_app_is_closing()
    {
        _shell.Quit();
        _shell.LockVault();
        Assert.Empty(_shell.Events);
    }

    [Fact]
    public async Task A_lock_during_a_save_wins_and_says_nothing()
    {
        _vault.During = _shell.LockVault;
        Assert.False(await _shell.TrySaveAsync(vault => vault.RemoveRecoveryPhrase()));
        Assert.Equal(VaultState.Locked, _vault.State);
        Assert.Equal("lock screen", _shell.Events[^1]);
        Assert.Empty(_shell.Toasts);
    }

    [Fact]
    public async Task A_failed_save_is_reported_without_details()
    {
        _vault.Failure = new InvalidOperationException("secret path");
        Assert.False(await _shell.TrySaveAsync(vault => vault.RemoveRecoveryPhrase()));
        Assert.Equal(["The change wasn't saved. Something went wrong. Try again."], _shell.Toasts);
    }

    [Fact]
    public void An_unexpected_error_locks_the_app()
    {
        Assert.True(_shell.Recover());
        Assert.Equal(VaultState.Locked, _vault.State);
        Assert.Equal(["Something went wrong, so ApexSessionTest locked itself. Your things are safe."], _shell.Toasts);
    }

    [Fact]
    public void A_message_for_a_hidden_window_waits()
    {
        _shell.Visible = false;
        _shell.Toast("later");
        Assert.Empty(_shell.Toasts);
        _shell.Open();
        _shell.Open();
        Assert.Equal(["later"], _shell.Toasts);
    }

    // Unlocking

    [Fact]
    public async Task Unlocking_reports_what_happened()
    {
        Assert.Equal("That password isn't right.", (await _shell.UnlockAsync("nope")).Error);
        Assert.Equal(new UnlockOutcome(null, false, false), await _shell.UnlockAsync(Right));

        var old = new Shell(new FakeVault { UpgradesOnUnlock = true });
        Assert.Equal(new UnlockOutcome(null, false, true), await old.UnlockAsync(Right));
    }

    [Fact]
    public async Task The_device_unlocks_and_its_answer_is_wiped()
    {
        (_vault.State, _shell.Signature) = (VaultState.Locked, FakeVault.RightSignature);
        Assert.Equal((true, null), await _shell.UnlockWithDeviceAsync(requested: false));
        Assert.Equal(VaultState.Unlocked, _vault.State);
        Assert.Equal([0], _shell.HandedOut);
    }

    [Theory]
    [InlineData(true, "Test Key didn't work. Use your master password.")]
    [InlineData(false, null)]
    public async Task Cancelling_the_device_is_only_mentioned_when_the_user_asked_for_it(bool requested, string? message)
    {
        _vault.State = VaultState.Locked;
        Assert.Equal((false, message), await _shell.UnlockWithDeviceAsync(requested));
        Assert.Equal(VaultState.Locked, _vault.State);
    }

    [Fact]
    public async Task A_wrong_answer_from_the_device_unlocks_nothing()
    {
        (_vault.State, _shell.Signature) = (VaultState.Locked, [8]);
        Assert.Equal((false, "Test Key couldn't unlock the vault. Use your master password."), await _shell.UnlockWithDeviceAsync(false));
        Assert.Equal(VaultState.Locked, _vault.State);
        Assert.Equal([0], _shell.HandedOut);
    }

    [Fact]
    public async Task An_answer_from_before_a_lock_unlocks_nothing()
    {
        (_shell.Signature, _shell.WhileAsking) = (FakeVault.RightSignature, _shell.LockVault);
        Assert.Equal((false, null), await _shell.UnlockWithDeviceAsync(true));
        Assert.Equal(VaultState.Locked, _vault.State);
        Assert.Equal([0], _shell.HandedOut);
    }

    // Asking who is there

    [Fact]
    public async Task The_device_is_enough_when_it_is_on()
    {
        (_vault.HasQuickUnlock, _shell.Signature) = (true, FakeVault.RightSignature);
        Assert.True(await _shell.ConfirmIdentityAsync("", ""));
        Assert.Equal(0, _shell.PasswordQuestions);
        Assert.Equal([0], _shell.HandedOut);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(8)]
    public async Task The_password_is_asked_when_the_device_fails(int? answer)
    {
        (_vault.HasQuickUnlock, _shell.Signature) = (true, answer is { } value ? [(byte)value] : null);
        Assert.True(await _shell.ConfirmIdentityAsync("", ""));
        Assert.Equal(1, _shell.PasswordQuestions);

        _shell.TypedPassword = "nope";
        Assert.False(await _shell.ConfirmIdentityAsync("", ""));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_lock_while_asking_means_no(bool device)
    {
        (_vault.HasQuickUnlock, _shell.Signature, _shell.WhileAsking) = (device, FakeVault.RightSignature, _shell.LockVault);
        Assert.False(await _shell.ConfirmIdentityAsync("", ""));
        Assert.Equal(device ? 0 : 1, _shell.PasswordQuestions);
    }

    // Password, phrase, quick unlock, backups

    [Theory]
    [InlineData(true, "Password changed. Turn Test Key on again to keep using it.")]
    [InlineData(false, "Password changed.")]
    public async Task A_new_password_drops_the_device_key(bool hadDevice, string message)
    {
        _vault.HasQuickUnlock = hadDevice;
        Assert.NotNull(await _shell.ChangePasswordAsync("nope", "new"));
        Assert.Empty(_shell.Toasts);

        Assert.Null(await _shell.ChangePasswordAsync(Right, "new"));
        Assert.Equal([message], _shell.Toasts);
        Assert.Equal(hadDevice, _shell.Events.Contains("device removed"));
    }

    [Fact]
    public async Task A_password_change_that_finished_before_a_lock_still_counts()
    {
        _vault.During = _shell.LockVault;
        Assert.Null(await _shell.ChangePasswordAsync(Right, "new"));
        Assert.Equal("new", _vault.Password);
        Assert.Equal(["Password changed."], _shell.Toasts);
        Assert.Equal(VaultState.Locked, _vault.State);
    }

    [Fact]
    public async Task Recovering_opens_the_app()
    {
        (_vault.State, _vault.HasRecoveryPhrase) = (VaultState.Locked, true);
        using var phrase = RecoveryPhrase.Create();
        Assert.Null(await _shell.CheckPhraseAsync(phrase));
        Assert.Null(await _shell.RecoverAsync(phrase, "new"));
        Assert.Equal(["home"], _shell.Events);
        Assert.Equal(["Password changed. Your 12 words still work."], _shell.Toasts);
    }

    [Fact]
    public async Task Quick_unlock_needs_the_password_and_the_device()
    {
        (_shell.TypedPassword, _shell.Signature) = ("nope", FakeVault.RightSignature);
        await _shell.TurnOnQuickUnlockAsync();
        Assert.False(_vault.HasQuickUnlock);

        (_shell.TypedPassword, _shell.Signature) = (Right, null);
        await _shell.TurnOnQuickUnlockAsync();
        Assert.False(_vault.HasQuickUnlock);

        _shell.Signature = FakeVault.RightSignature;
        await _shell.TurnOnQuickUnlockAsync();
        Assert.True(_vault.HasQuickUnlock);
        Assert.Equal([0], _shell.HandedOut);

        await _shell.TurnOffQuickUnlockAsync();
        Assert.False(_vault.HasQuickUnlock);
        Assert.Equal("device removed", _shell.Events[^1]);
    }

    [Fact]
    public async Task The_device_key_stays_when_turning_it_off_was_not_saved()
    {
        (_vault.HasQuickUnlock, _vault.Failure) = (true, new IOException());
        await _shell.TurnOffQuickUnlockAsync();
        Assert.True(_vault.HasQuickUnlock);
        Assert.DoesNotContain("device removed", _shell.Events);
    }

    [Fact]
    public async Task Backups_say_what_was_added()
    {
        Assert.NotNull(await _shell.ExportBackupAsync("", "nope"));
        Assert.Null(await _shell.ExportBackupAsync("", Right));
        Assert.Null(await _shell.ImportBackupAsync("", Right));
        using var phrase = RecoveryPhrase.Create();
        Assert.Null(await _shell.ImportBackupAsync("", phrase));
        Assert.Equal(["Backup saved.", "2 things added.", "That thing is already in your list."], _shell.Toasts);
    }

    [Fact]
    public async Task Wrong_backup_passwords_do_not_hold_up_unlocking()
    {
        for (var i = 0; i < 5; i++) Assert.NotNull(await _shell.ImportBackupAsync("", "nope"));
        Assert.StartsWith("Too many tries.", await _shell.ImportBackupAsync("", Right));
        Assert.Null((await _shell.UnlockAsync(Right)).Error);
    }
}
