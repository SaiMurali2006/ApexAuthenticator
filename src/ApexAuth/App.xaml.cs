using System.Diagnostics;
using System.Runtime.InteropServices;
using ApexAuth.Platform;
using Microsoft.UI.Xaml;

namespace ApexAuth;

public partial class App : Application
{
    private const uint MessageBoxError = 0x10;
    private AppHost? _host;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            // Type and stack only: an exception message could carry a secret.
            Debug.WriteLine($"{e.Exception.GetType()}\n{e.Exception.StackTrace}");
            e.Handled = _host?.TryRecover() ?? false;
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Not earlier: with the DLL search path restricted before this point, WinUI can't find its theme resources and the app dies on startup.
        ProcessHardening.Apply();
        try
        {
            _host = new AppHost();
            _host.Start();
        }
        catch (Exception ex)
        {
            // Nothing secret is loaded yet, so the message is safe to show.
            MessageBox(0, $"ApexAuth couldn't start. Restart your PC and try again.\n\n{ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}", "ApexAuth", MessageBoxError);
            Environment.Exit(1);
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string caption, uint type);
}
