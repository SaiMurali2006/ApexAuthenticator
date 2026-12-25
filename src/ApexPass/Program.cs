using Apex.Platform;
using ApexPass.Core;

namespace ApexPass;

internal static class Program
{
    // A second launch only signals the running instance, so it ends before WinUI loads.
    [STAThread]
    private static void Main()
    {
        if (SingleInstance.TryAcquire(ApexPassApp.Identity.Name, ApexPassApp.Identity.DataDirectory)) XamlGeneratedProgram.XamlGeneratedMain();
    }
}
