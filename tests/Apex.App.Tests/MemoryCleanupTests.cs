using System.Runtime.CompilerServices;
using Apex.Vault;

namespace Apex.App.Tests;

public sealed class MemoryCleanupTests
{
    private readonly FakeVault _vault = new() { State = VaultState.Locked };
    private bool _hidden = true;

    private MemoryCleanup Cleanup => new(_vault, () => _hidden) { Delay = TimeSpan.FromMilliseconds(20) };

    [Fact]
    public async Task Closed_screens_are_gone_afterwards()
    {
        var screen = MakeAndDrop();
        Assert.True(await Cleanup.RequestAsync());
        Assert.False(screen.IsAlive);
    }

    [Fact]
    public async Task Nothing_moves_while_the_vault_is_open()
    {
        _vault.State = VaultState.Unlocked;
        Assert.False(await Cleanup.RequestAsync());
    }

    [Fact]
    public async Task Nothing_happens_while_someone_is_looking()
    {
        var waiting = Cleanup.RequestAsync();
        _hidden = false;
        Assert.False(await waiting);
    }

    [Fact]
    public async Task Only_the_last_of_several_requests_counts()
    {
        var cleanup = Cleanup;
        var cleaned = await Task.WhenAll(cleanup.RequestAsync(), cleanup.RequestAsync(), cleanup.RequestAsync());
        Assert.Equal([false, false, true], cleaned);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference MakeAndDrop() => new(new byte[1000]);
}
