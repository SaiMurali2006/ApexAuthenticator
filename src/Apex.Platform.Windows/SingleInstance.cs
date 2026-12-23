using System.Security.Cryptography;
using System.Text;

namespace Apex.Platform;

public static class SingleInstance
{
    private const uint AnyProcess = uint.MaxValue;
    private static readonly Lock Gate = new();
    private static Action? _showRequested;
    private static EventWaitHandle? _signal;
    private static Mutex? _mutex;
    private static RegisteredWaitHandle? _wait;

    // False when another instance (keyed by data directory) already runs; that instance is told to show itself.
    public static bool TryAcquire(string appName, string dataDirectory)
    {
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDirectory)).ToUpperInvariant();
        var name = appName + "." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)), 0, 16);
        var scope = new NamedWaitHandleOptions { CurrentUserOnly = true, CurrentSessionOnly = true };
        EventWaitHandle? signal = null;
        try
        {
            // The event exists before anyone can win the mutex, so a signal always reaches the winner.
            signal = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".show", scope, out _);
            var mutex = new Mutex(false, name, scope, out var first);
            if (first)
            {
                lock (Gate)
                {
                    (_signal, _mutex) = (signal, mutex);
                    ListenIfReady();
                }
                return true;
            }
            mutex.Dispose();
            Native.AllowSetForegroundWindow(AnyProcess);
            signal.Set();
        }
        catch (Exception e) when (e is UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            // Another instance holds the names at a higher privilege level, so it cannot be signalled from here.
        }
        signal?.Dispose();
        return false;
    }

    // Raised on a background thread when a second launch happened.
    public static event Action? ShowRequested
    {
        add { lock (Gate) { _showRequested += value; ListenIfReady(); } }
        remove { lock (Gate) _showRequested -= value; }
    }

    // Waiting starts with the first subscriber, so a launch that arrives during startup stays pending in the event.
    private static void ListenIfReady()
    {
        if (_wait is null && _signal is not null && _showRequested is not null)
            _wait = ThreadPool.RegisterWaitForSingleObject(_signal, (_, _) => _showRequested?.Invoke(), null, Timeout.Infinite, executeOnlyOnce: false);
    }
}
