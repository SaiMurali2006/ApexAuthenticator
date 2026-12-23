using Windows.UI;

namespace ApexAuth.Platform;

// Shell_NotifyIcon on its own message-only window. Events arrive on the UI thread that created it. Survives Explorer restarts.
public sealed class TrayIcon : IDisposable
{
    public TrayIcon(Color accent) => throw new NotImplementedException();
    public event Action? ShowRequested { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    public event Action? LockRequested { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    public event Action? ExitRequested { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    public bool CanLock { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
    public void SetAccent(Color accent) => throw new NotImplementedException();
    public void Dispose() => throw new NotImplementedException();
}
