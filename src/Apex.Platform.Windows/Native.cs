using System.Runtime.InteropServices;

namespace Apex.Platform;

[StructLayout(LayoutKind.Sequential)]
internal struct NativePoint { public int X, Y; }

[StructLayout(LayoutKind.Sequential)]
internal struct NativeRect { public int Left, Top, Right, Bottom; }

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeWindowClass
{
    public uint Size, Style;
    public delegate* unmanaged<nint, uint, nuint, nint, nint> Procedure;
    public int ClassExtra, WindowExtra;
    public nint Instance, Icon, Cursor, Background;
    public char* MenuName, ClassName;
    public nint SmallIcon;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NotifyIconData
{
    public uint Size;
    public nint Window;
    public uint Id, Flags, CallbackMessage;
    public nint Icon;
    public fixed char Tip[128];
    public uint State, StateMask;
    public fixed char Info[256];
    public uint Version;
    public fixed char InfoTitle[64];
    public uint InfoFlags;
    public Guid Item;
    public nint BalloonIcon;
}

[StructLayout(LayoutKind.Sequential)]
internal struct BitmapInfoHeader
{
    public uint Size;
    public int Width, Height;
    public ushort Planes, BitCount;
    public uint Compression, ImageSize;
    public int XPixelsPerMeter, YPixelsPerMeter;
    public uint ColorsUsed, ColorsImportant;
}

internal static unsafe partial class Native
{
    public const uint WM_NULL = 0x0000, WM_QUERYENDSESSION = 0x0011, WM_ENDSESSION = 0x0016, WM_CONTEXTMENU = 0x007B,
        WM_SETICON = 0x0080, WM_NCDESTROY = 0x0082, WM_TIMER = 0x0113, WM_POWERBROADCAST = 0x0218,
        WM_WTSSESSION_CHANGE = 0x02B1, WM_USER = 0x0400, WM_APP = 0x8000;

    // Windows and messages
    [LibraryImport("kernel32.dll")] public static partial nint GetModuleHandleW(char* name);
    [LibraryImport("user32.dll", SetLastError = true)] public static partial ushort RegisterClassExW(NativeWindowClass* windowClass);
    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial nint CreateWindowExW(uint exStyle, nint classAtom, char* name, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [LibraryImport("user32.dll")] public static partial nint DefWindowProcW(nint window, uint message, nuint wParam, nint lParam);
    [LibraryImport("user32.dll")] public static partial int DestroyWindow(nint window);
    [LibraryImport("user32.dll")] public static partial nint GetWindowLongPtrW(nint window, int index);
    [LibraryImport("user32.dll")] public static partial nint SetWindowLongPtrW(nint window, int index, nint value);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] public static partial uint RegisterWindowMessageW(string name);
    [LibraryImport("user32.dll")] public static partial int ChangeWindowMessageFilterEx(nint window, uint message, uint action, nint status);
    [LibraryImport("user32.dll")] public static partial nint SendMessageW(nint window, uint message, nuint wParam, nint lParam);
    [LibraryImport("user32.dll")] public static partial int PostMessageW(nint window, uint message, nuint wParam, nint lParam);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] public static partial nint FindWindowW(string className, string? name);
    [LibraryImport("user32.dll")] public static partial nuint SetTimer(nint window, nuint id, uint milliseconds, nint callback);
    [LibraryImport("user32.dll")] public static partial int KillTimer(nint window, nuint id);
    [LibraryImport("user32.dll")] public static partial int SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [LibraryImport("user32.dll")] public static partial int IsWindowVisible(nint window);
    [LibraryImport("user32.dll")] public static partial int IsIconic(nint window);
    [LibraryImport("user32.dll")] public static partial int SetForegroundWindow(nint window);
    [LibraryImport("user32.dll")] public static partial int AllowSetForegroundWindow(uint processId);
    [LibraryImport("user32.dll")] public static partial int SetWindowDisplayAffinity(nint window, uint affinity);
    [LibraryImport("dwmapi.dll")] public static partial int DwmSetWindowAttribute(nint window, uint attribute, void* value, uint size);
    [LibraryImport("dwmapi.dll")] public static partial int DwmGetWindowAttribute(nint window, uint attribute, void* value, uint size);
    [LibraryImport("comctl32.dll")]
    public static partial int SetWindowSubclass(nint window, delegate* unmanaged<nint, uint, nuint, nint, nuint, nuint, nint> procedure, nuint id, nuint data);
    [LibraryImport("comctl32.dll")]
    public static partial int RemoveWindowSubclass(nint window, delegate* unmanaged<nint, uint, nuint, nint, nuint, nuint, nint> procedure, nuint id);
    [LibraryImport("comctl32.dll")] public static partial nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);

    // Metrics
    [LibraryImport("user32.dll")] public static partial int GetCursorPos(NativePoint* point);
    [LibraryImport("user32.dll")] public static partial uint GetDpiForWindow(nint window);
    [LibraryImport("user32.dll")] public static partial uint GetDpiForSystem();
    [LibraryImport("shcore.dll")] public static partial int GetDpiForMonitor(nint monitor, int type, uint* x, uint* y);
    [LibraryImport("user32.dll")] public static partial int GetSystemMetricsForDpi(int index, uint dpi);
    [LibraryImport("user32.dll")] public static partial int GetSystemMetrics(int index);
    [LibraryImport("user32.dll")] public static partial uint GetDoubleClickTime();
    [LibraryImport("kernel32.dll")] public static partial ulong GetTickCount64();
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] public static partial int MessageBoxW(nint owner, string text, string caption, uint type);

    // Tray, menu and icons
    [LibraryImport("shell32.dll")] public static partial int Shell_NotifyIconW(uint message, NotifyIconData* data);
    [LibraryImport("user32.dll")] public static partial nint CreatePopupMenu();
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] public static partial int AppendMenuW(nint menu, uint flags, nuint id, string? text);
    [LibraryImport("user32.dll")] public static partial int SetMenuDefaultItem(nint menu, uint item, uint byPosition);
    [LibraryImport("user32.dll")] public static partial int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint parameters);
    [LibraryImport("user32.dll")] public static partial int DestroyMenu(nint menu);
    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial nint CreateIconFromResourceEx(byte* bits, uint size, int isIcon, uint version, int width, int height, uint flags);
    [LibraryImport("user32.dll")] public static partial int DestroyIcon(nint icon);
    // Undocumented but unchanged since Windows 10 1903. Lets classic popup menus follow the Windows app theme.
    [LibraryImport("uxtheme.dll", EntryPoint = "#135")] public static partial int SetPreferredAppMode(int mode);
    [LibraryImport("uxtheme.dll", EntryPoint = "#136")] public static partial void FlushMenuThemes();

    // Clipboard
    [LibraryImport("user32.dll")] public static partial int OpenClipboard(nint owner);
    [LibraryImport("user32.dll")] public static partial int CloseClipboard();
    [LibraryImport("user32.dll")] public static partial int EmptyClipboard();
    [LibraryImport("user32.dll")] public static partial nint SetClipboardData(uint format, nint data);
    [LibraryImport("user32.dll")] public static partial nint GetClipboardData(uint format);
    [LibraryImport("user32.dll")] public static partial uint EnumClipboardFormats(uint previous);
    [LibraryImport("user32.dll")] public static partial nint GetClipboardOwner();
    [LibraryImport("user32.dll")] public static partial uint GetClipboardSequenceNumber();
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] public static partial uint RegisterClipboardFormatW(string name);
    [LibraryImport("kernel32.dll")] public static partial nint GlobalAlloc(uint flags, nuint size);
    [LibraryImport("kernel32.dll")] public static partial nuint GlobalSize(nint memory);
    [LibraryImport("kernel32.dll")] public static partial void* GlobalLock(nint memory);
    [LibraryImport("kernel32.dll")] public static partial int GlobalUnlock(nint memory);
    [LibraryImport("kernel32.dll")] public static partial nint GlobalFree(nint memory);

    // Screen
    [LibraryImport("user32.dll")] public static partial nint GetDC(nint window);
    [LibraryImport("user32.dll")] public static partial int ReleaseDC(nint window, nint dc);
    [LibraryImport("gdi32.dll")] public static partial nint CreateCompatibleDC(nint dc);
    [LibraryImport("gdi32.dll")] public static partial int DeleteDC(nint dc);
    [LibraryImport("gdi32.dll")] public static partial nint CreateDIBSection(nint dc, BitmapInfoHeader* info, uint usage, void** bits, nint section, uint offset);
    [LibraryImport("gdi32.dll")] public static partial nint SelectObject(nint dc, nint item);
    [LibraryImport("gdi32.dll")] public static partial int DeleteObject(nint item);
    [LibraryImport("gdi32.dll")] public static partial int BitBlt(nint target, int x, int y, int width, int height, nint source, int sourceX, int sourceY, uint operation);
    [LibraryImport("gdi32.dll")] public static partial int GdiFlush();

    // Session, power and process
    [LibraryImport("wtsapi32.dll")] public static partial int WTSRegisterSessionNotification(nint window, uint flags);
    [LibraryImport("wtsapi32.dll")] public static partial int WTSUnRegisterSessionNotification(nint window);
    [LibraryImport("user32.dll")] public static partial nint RegisterSuspendResumeNotification(nint recipient, uint flags);
    [LibraryImport("user32.dll")] public static partial int UnregisterSuspendResumeNotification(nint handle);
    [LibraryImport("kernel32.dll")] public static partial int SetDefaultDllDirectories(uint flags);
    [LibraryImport("kernel32.dll")] public static partial nint GetCurrentProcess();
    [LibraryImport("kernel32.dll")] public static partial int WerGetFlags(nint process, uint* flags);
    [LibraryImport("kernel32.dll")] public static partial int WerSetFlags(uint flags);
}
