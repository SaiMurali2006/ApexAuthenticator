namespace Apex.Modules.Tests;

// What code can do to the world outside its own memory. A module's README lists the ones it has, and the checks compare that list with the compiled code.
internal static class Powers
{
    // No module may have these. The sync module will be the first exception, and it will be a module of its own.
    public static readonly string[] Forbidden = ["Network", "Web pages and other apps", "Registry", "Loading code"];

    private static readonly (string Power, string[] Prefixes)[] Rules =
    [
        ("Network",
        [
            "System.Net.", "Windows.Networking.", "Windows.Web.", "Microsoft.Web.", "Microsoft.UI.Xaml.Controls.WebView2",
            "Windows.Media.Playback.", "Windows.Media.Core.", "Microsoft.UI.Xaml.Media.Imaging.BitmapImage.", "Windows.Storage.StorageFile.GetFileFromApplicationUriAsync"
        ]),
        ("Web pages and other apps",
        [
            "Windows.System.Launcher", "System.Diagnostics.Process", "Microsoft.UI.Xaml.Controls.HyperlinkButton.set_NavigateUri", "Microsoft.UI.Xaml.Documents.Hyperlink.set_NavigateUri"
        ]),
        ("Registry", ["Microsoft.Win32.Registry"]),
        ("Loading code",
        [
            "System.Reflection.Assembly.Load", "System.Runtime.Loader.", "System.Reflection.Emit.", "System.Activator", "System.Type.GetType.", "System.Type.InvokeMember",
            "System.Reflection.MethodBase.Invoke", "System.Reflection.MethodInfo.Invoke", "System.Runtime.InteropServices.NativeLibrary",
            "System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer", "Microsoft.CSharp."
        ]),
        ("Files",
        [
            "System.IO.File.", "System.IO.FileInfo", "System.IO.FileStream", "System.IO.Directory.", "System.IO.DirectoryInfo.", "System.IO.DriveInfo", "System.IO.RandomAccess",
            "System.IO.MemoryMappedFiles.", "System.IO.IsolatedStorage.", "Windows.Storage.StorageFile", "Windows.Storage.StorageFolder", "Windows.Storage.ApplicationData"
        ]),
        ("File dialogs", ["Microsoft.Windows.Storage.Pickers.", "Windows.Storage.Pickers."]),
        ("Clipboard", ["Windows.ApplicationModel.DataTransfer.", "user32.dll!OpenClipboard", "user32.dll!SetClipboardData", "user32.dll!GetClipboardData"]),
        ("Screen capture", ["gdi32.dll!BitBlt", "Windows.Graphics.Capture."]),
        ("Windows Hello", ["Windows.Security.Credentials."]),
        ("Environment variables", ["System.Environment.GetEnvironmentVariable", "System.Environment.SetEnvironmentVariable"]),
        ("Other running programs", ["System.IO.Pipes.", "System.Threading.EventWaitHandle", "System.Threading.Mutex", "user32.dll!FindWindowW"]),
        ("Cryptography", ["System.Security.Cryptography.", "NSec."]),
    ];

    // Wiping memory, comparing bytes, errors and random numbers are not cryptography that needs a review.
    private static readonly string[] Harmless =
    [
        "System.Security.Cryptography.CryptographicOperations", "System.Security.Cryptography.CryptographicException", "System.Security.Cryptography.RandomNumberGenerator"
    ];

    public static IReadOnlySet<string> Of(Compiled code)
    {
        var powers = new HashSet<string>();
        if (code.NativeCalls.Count > 0) powers.Add("Direct calls into Windows");
        foreach (var use in code.Uses.Concat(code.NativeCalls))
        {
            if (Harmless.Any(name => use.StartsWith(name, StringComparison.Ordinal))) continue;
            // The dot stands for "a member of", so "System.IO.File." doesn't match FileMode.
            foreach (var (power, prefixes) in Rules)
                if (prefixes.Any(prefix => (use + ".").StartsWith(prefix, StringComparison.Ordinal))) powers.Add(power);
        }
        return powers;
    }
}
