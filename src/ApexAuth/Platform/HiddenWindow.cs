using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ApexAuth.Platform;

// Never shown. Top-level rather than message-only, because message-only windows miss broadcasts such as TaskbarCreated.
internal sealed unsafe class HiddenWindow : IDisposable
{
    private const int UserData = -21;
    private const uint ToolWindow = 0x80, Popup = 0x80000000;
    private static readonly ushort ClassAtom = RegisterClass();

    private readonly Func<uint, nuint, nint, bool> _handler;
    private GCHandle _self;

    // The handler returns true when it dealt with the message.
    public HiddenWindow(Func<uint, nuint, nint, bool> handler)
    {
        _handler = handler;
        Handle = Native.CreateWindowExW(ToolWindow, ClassAtom, null, Popup, 0, 0, 0, 0, 0, 0, Native.GetModuleHandleW(null), 0);
        if (Handle == 0) throw new Win32Exception();
        _self = GCHandle.Alloc(this);
        Native.SetWindowLongPtrW(Handle, UserData, GCHandle.ToIntPtr(_self));
    }

    public nint Handle { get; private set; }

    public void Dispose()
    {
        if (Handle == 0) return;
        Native.SetWindowLongPtrW(Handle, UserData, 0);
        Native.DestroyWindow(Handle);
        Handle = 0;
        _self.Free();
    }

    private static ushort RegisterClass()
    {
        fixed (char* name = "ApexAuth.HiddenWindow")
        {
            var windowClass = new NativeWindowClass
            {
                Size = (uint)sizeof(NativeWindowClass),
                Procedure = &Procedure,
                Instance = Native.GetModuleHandleW(null),
                ClassName = name,
            };
            var atom = Native.RegisterClassExW(&windowClass);
            return atom != 0 ? atom : throw new Win32Exception();
        }
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nuint wParam, nint lParam)
    {
        var data = Native.GetWindowLongPtrW(window, UserData);
        return data != 0 && ((HiddenWindow)GCHandle.FromIntPtr(data).Target!)._handler(message, wParam, lParam)
            ? 0
            : Native.DefWindowProcW(window, message, wParam, lParam);
    }
}
