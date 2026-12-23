namespace Apex.Platform;

// Shell_NotifyIcon on its own hidden window. Events arrive on the UI thread that created it. Survives Explorer restarts.
public sealed unsafe class TrayIcon : IDisposable
{
    private const uint CallbackMessage = Native.WM_APP + 1;
    private const uint Selected = Native.WM_USER, KeySelected = Native.WM_USER + 1;
    private const uint Add = 0, Modify = 1, Delete = 2, SetVersion = 4;
    private const uint HasMessage = 0x1, HasIcon = 0x2, HasTip = 0x4, ShowTip = 0x80;
    private const uint IconId = 1, Version4 = 4;
    private const uint Grayed = 0x1, Separator = 0x800;
    private const uint BottomAlign = 0x20, RightAlign = 0x8, RightButton = 0x2, NoNotify = 0x80, ReturnCommand = 0x100;
    private const uint NoSize = 0x1, NoZOrder = 0x4, NoActivate = 0x10, AllowMessage = 1;
    private const int SmallIconWidth = 49, MenuDropAlignment = 40, AllowDark = 1;
    private const nuint RetryTimer = 1;
    private const uint RetryMilliseconds = 3000;
    private enum Command : uint { None, Open, Lock, Exit }

    private readonly uint _taskbarCreated = Native.RegisterWindowMessageW("TaskbarCreated");
    private readonly HiddenWindow _window;
    private readonly string _appName;
    private readonly Func<int, byte[]> _drawIcon;
    private nint _icon;
    private ulong _lastSelect;

    // `drawIcon` returns straight-alpha BGRA pixels for a square of the given size.
    public TrayIcon(string appName, Func<int, byte[]> drawIcon)
    {
        (_appName, _drawIcon) = (appName, drawIcon);
        _window = new HiddenWindow(OnMessage);
        // Explorer's broadcast would otherwise be blocked when the app runs elevated.
        Native.ChangeWindowMessageFilterEx(_window.Handle, _taskbarCreated, AllowMessage, 0);
        Native.SetPreferredAppMode(AllowDark);
        AddToTaskbar();
    }

    public event Action? ShowRequested;
    public event Action? LockRequested;
    public event Action? ExitRequested;
    public bool CanLock { get; set; }

    // For when the icon looks different, such as in a new accent colour.
    public void Redraw()
    {
        Draw();
        // Fails while Explorer is restarting; AddToTaskbar then picks up the new icon.
        Send(Modify);
    }

    public void Dispose()
    {
        if (_window.Handle == 0) return;
        Send(Delete);
        _window.Dispose();
        Native.DestroyIcon(_icon);
        _icon = 0;
    }

    private void AddToTaskbar()
    {
        Native.KillTimer(_window.Handle, RetryTimer);
        Draw();
        // The shell can time out while busy at sign-in, sometimes after adding the icon, so an existing one counts too.
        if ((Send(Add) || Send(Modify)) && Send(SetVersion)) return;
        Native.SetTimer(_window.Handle, RetryTimer, RetryMilliseconds, 0);
    }

    private void Draw()
    {
        var taskbar = Native.FindWindowW("Shell_TrayWnd", null);
        var dpi = taskbar != 0 ? Native.GetDpiForWindow(taskbar) : 0;
        var icon = IconImage.Create(Native.GetSystemMetricsForDpi(SmallIconWidth, dpi != 0 ? dpi : Native.GetDpiForSystem()), _drawIcon);
        // The shell keeps its own copy, so the previous icon can go at once.
        if (_icon != 0) Native.DestroyIcon(_icon);
        _icon = icon;
    }

    private bool Send(uint action)
    {
        var data = new NotifyIconData
        {
            Size = (uint)sizeof(NotifyIconData),
            Window = _window.Handle,
            Id = IconId,
            Flags = HasMessage | HasIcon | HasTip | ShowTip,
            CallbackMessage = CallbackMessage,
            Icon = _icon,
            Version = Version4,
        };
        _appName.CopyTo(new Span<char>(data.Tip, 128));
        return Native.Shell_NotifyIconW(action, &data) != 0;
    }

    private bool OnMessage(uint message, nuint wParam, nint lParam)
    {
        // Also broadcast when the primary display's scale changes, which needs a new icon size.
        if (message == _taskbarCreated)
        {
            AddToTaskbar();
            return true;
        }
        switch (message)
        {
            case Native.WM_TIMER when wParam == RetryTimer:
                AddToTaskbar();
                return true;
            case CallbackMessage:
                switch ((uint)lParam & 0xFFFF)
                {
                    case Selected or KeySelected:
                        OnSelected();
                        break;
                    case Native.WM_CONTEXTMENU:
                        ShowMenu((short)(wParam & 0xFFFF), (short)(wParam >> 16 & 0xFFFF));
                        break;
                }
                return true;
            default:
                return false;
        }
    }

    // A double click arrives as two selections; the second must not open the window again.
    private void OnSelected()
    {
        var now = Native.GetTickCount64();
        var repeated = now - _lastSelect < Native.GetDoubleClickTime();
        _lastSelect = now;
        if (!repeated) ShowRequested?.Invoke();
    }

    private void ShowMenu(int x, int y)
    {
        Native.FlushMenuThemes();
        // The menu takes its scale from the monitor its owner is on.
        Native.SetWindowPos(_window.Handle, 0, x, y, 0, 0, NoSize | NoZOrder | NoActivate);

        var menu = Native.CreatePopupMenu();
        if (menu == 0) return;
        Native.AppendMenuW(menu, 0, (nuint)Command.Open, $"Open {_appName}");
        Native.AppendMenuW(menu, CanLock ? 0 : Grayed, (nuint)Command.Lock, "Lock");
        Native.AppendMenuW(menu, Separator, 0, null);
        Native.AppendMenuW(menu, 0, (nuint)Command.Exit, "Exit");
        Native.SetMenuDefaultItem(menu, (uint)Command.Open, 0);

        // Without the foreground call and the trailing WM_NULL the menu stays open when the user clicks elsewhere.
        Native.SetForegroundWindow(_window.Handle);
        var side = Native.GetSystemMetrics(MenuDropAlignment) != 0 ? RightAlign : 0;
        var command = (Command)Native.TrackPopupMenuEx(menu, side | BottomAlign | RightButton | NoNotify | ReturnCommand, x, y, _window.Handle, 0);
        Native.PostMessageW(_window.Handle, Native.WM_NULL, 0, 0);
        Native.DestroyMenu(menu);

        switch (command)
        {
            case Command.Open: ShowRequested?.Invoke(); break;
            case Command.Lock: LockRequested?.Invoke(); break;
            case Command.Exit: ExitRequested?.Invoke(); break;
        }
    }
}
