using Microsoft.UI.Xaml;

namespace ApexAuth.Platform;

// Raises SessionEnding on Windows lock, sign-out and suspend.
public sealed class SessionWatcher : IDisposable
{
    public SessionWatcher(Window window) => throw new NotImplementedException();
    public event Action? SessionEnding { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    public void Dispose() => throw new NotImplementedException();
}
