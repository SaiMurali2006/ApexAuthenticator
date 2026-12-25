using System.Runtime.InteropServices;

namespace Apex.Platform;

// Copies codes flagged to skip clipboard history, cloud clipboard and monitors; clears after ClearAfter only if still ours.
public sealed unsafe class SecureClipboard : IDisposable
{
    public static readonly TimeSpan ClearAfter = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(1);
    private const uint UnicodeText = 13, MoveableZeroed = 0x42;
    private const nuint ClearTimer = 1;
    private const int OpenAttempts = 10, OpenDelayMilliseconds = 10;

    // Windows reads the last two as a DWORD where 0 means "no"; the first only has to be present.
    private readonly uint[] _privacyFormats =
    [
        Native.RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"),
        Native.RegisterClipboardFormatW("CanIncludeInClipboardHistory"),
        Native.RegisterClipboardFormatW("CanUploadToCloudClipboard"),
    ];
    private readonly HiddenWindow _window;
    // Clipboard sequence number of our copy, or 0 when the clipboard is not ours.
    private uint _sequence;

    public SecureClipboard() => _window = new HiddenWindow(OnMessage);

    // False when the clipboard was busy or refused the data. A code is never placed without its privacy flags.
    public bool Copy(ReadOnlySpan<char> code)
    {
        if (!TryOpen(_window.Handle)) return false;
        Native.KillTimer(_window.Handle, ClearTimer);
        _sequence = 0;
        bool placed;
        try
        {
            placed = Native.EmptyClipboard() != 0
                && Array.TrueForAll(_privacyFormats, format => Place(format, default, sizeof(uint)))
                && Place(UnicodeText, code, (code.Length + 1) * sizeof(char));
            if (!placed) Native.EmptyClipboard();
        }
        finally { Native.CloseClipboard(); }
        if (!placed) return false;

        // Read after closing, because closing adds synthesised formats. If someone else took over in between, it is no longer ours.
        var sequence = Native.GetClipboardSequenceNumber();
        if (Native.GetClipboardOwner() != _window.Handle) return true;
        _sequence = sequence;
        Native.SetTimer(_window.Handle, ClearTimer, (uint)ClearAfter.TotalMilliseconds, 0);
        return true;
    }

    public void ClearIfOurs()
    {
        Native.KillTimer(_window.Handle, ClearTimer);
        if (Native.GetClipboardSequenceNumber() != _sequence) _sequence = 0;
        if (_sequence == 0) return;
        if (!TryOpen(_window.Handle))
        {
            Native.SetTimer(_window.Handle, ClearTimer, (uint)RetryAfter.TotalMilliseconds, 0);
            return;
        }
        // Checked again now that nobody else can change it.
        if (Native.GetClipboardSequenceNumber() == _sequence) Native.EmptyClipboard();
        Native.CloseClipboard();
        _sequence = 0;
    }

    public void Dispose()
    {
        if (_window.Handle == 0) return;
        ClearIfOurs();
        _window.Dispose();
    }

    private bool OnMessage(uint message, nuint wParam, nint lParam)
    {
        if (message != Native.WM_TIMER || wParam != ClearTimer) return false;
        ClearIfOurs();
        return true;
    }

    // Another process often holds the clipboard for a few milliseconds.
    internal static bool TryOpen(nint owner)
    {
        for (var attempt = 1; Native.OpenClipboard(owner) == 0; attempt++)
        {
            if (attempt == OpenAttempts) return false;
            Thread.Sleep(OpenDelayMilliseconds);
        }
        return true;
    }

    // Puts the text into size bytes of otherwise zeroed memory.
    private static bool Place(uint format, ReadOnlySpan<char> text, int size)
    {
        if (format == 0) return false;
        var memory = Native.GlobalAlloc(MoveableZeroed, (nuint)size);
        if (memory == 0) return false;
        var target = Native.GlobalLock(memory);
        if (target != null)
        {
            text.CopyTo(new Span<char>(target, size / sizeof(char)));
            Native.GlobalUnlock(memory);
            // On success the system owns the memory.
            if (Native.SetClipboardData(format, memory) != 0) return true;
            target = Native.GlobalLock(memory);
            if (target != null) NativeMemory.Clear(target, (nuint)size);
            Native.GlobalUnlock(memory);
        }
        Native.GlobalFree(memory);
        return false;
    }
}
