using Apex.Platform;
using ApexAuth.Core;

namespace ApexAuth;

internal static class Program
{
    // A second launch only signals the running instance, so it ends before WinUI loads.
    [STAThread]
    private static void Main()
    {
        if (SingleInstance.TryAcquire(ApexAuthApp.Identity.Name, ApexAuthApp.Identity.DataDirectory)) XamlGeneratedProgram.XamlGeneratedMain();
    }
}
