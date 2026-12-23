using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;

namespace ApexAuth.Platform;

// Raises SessionEnding on Windows lock, sign-out and suspend. One cause can raise it more than once.
public sealed unsafe class SessionWatcher : IDisposable
{
    private const nuint SubclassId = 1;
    private const nuint ConsoleDisconnect = 2, RemoteDisconnect = 4, SessionLogoff = 6, SessionLock = 7;
    private const nuint Suspend = 4;

    private readonly nint _hwnd;
    private readonly bool _watchesSession;
    private readonly nint _suspendRegistration;
    private GCHandle _self;

    public SessionWatcher(Window window)
    {
        _hwnd = NativeWindow.Handle(window);
        _self = GCHandle.Alloc(this);
        if (Native.SetWindowSubclass(_hwnd, &Procedure, SubclassId, (nuint)GCHandle.ToIntPtr(_self)) == 0)
        {
            _self.Free();
            throw new Win32Exception("The window cannot be watched for session changes.");
        }
        _watchesSession = Native.WTSRegisterSessionNotification(_hwnd, 0) != 0;
        // Modern Standby devices only announce suspend to windows that ask for it.
        _suspendRegistration = Native.RegisterSuspendResumeNotification(_hwnd, 0);
    }

    public event Action? SessionEnding;

    public void Dispose()
    {
        if (!_self.IsAllocated) return;
        if (_watchesSession) Native.WTSUnRegisterSessionNotification(_hwnd);
        if (_suspendRegistration != 0) Native.UnregisterSuspendResumeNotification(_suspendRegistration);
        Native.RemoveWindowSubclass(_hwnd, &Procedure, SubclassId);
        _self.Free();
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        var watcher = (SessionWatcher)GCHandle.FromIntPtr((nint)data).Target!;
        var ending = message switch
        {
            Native.WM_WTSSESSION_CHANGE => wParam is SessionLock or SessionLogoff or ConsoleDisconnect or RemoteDisconnect,
            Native.WM_QUERYENDSESSION => true,
            Native.WM_ENDSESSION => wParam != 0,
            Native.WM_POWERBROADCAST => wParam == Suspend,
            _ => false,
        };
        // Synchronous on purpose: the process may be frozen or ended as soon as this returns.
        if (ending) watcher.SessionEnding?.Invoke();
        if (message == Native.WM_NCDESTROY) watcher.Dispose();
        return Native.DefSubclassProc(window, message, wParam, lParam);
    }
}
