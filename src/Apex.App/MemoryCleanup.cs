using Apex.Vault;

namespace Apex.App;

// Gives back the memory of closed screens. .NET only cleans up when it needs room for something new, and an app that waits in the tray never does.
public sealed class MemoryCleanup(IVault vault, Func<bool> isHidden)
{
    private int _requests;

    // Long enough for the window to be gone, and for someone who opens it again straight away.
    public TimeSpan Delay { get; init; } = TimeSpan.FromSeconds(2);

    // Cleans up once nobody has asked again for a while. True if this request did it.
    public async Task<bool> RequestAsync()
    {
        var request = ++_requests;
        await Task.Delay(Delay);
        // Never with an open vault: cleaning up moves data around in memory and could leave copies of secrets behind.
        if (request != _requests || vault.State == VaultState.Unlocked || !isHidden()) return false;
        await Task.Run(Clean);
        return true;
    }

    private static void Clean()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        // Screens let go of the system's own memory in their finalizers, and only then can the rest go.
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }
}
