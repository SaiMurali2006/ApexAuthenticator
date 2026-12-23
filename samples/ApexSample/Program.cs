using Apex.Platform;

namespace ApexSample;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        if (SingleInstance.TryAcquire(SampleHost.Identity.Name, SampleHost.Identity.DataDirectory)) XamlGeneratedProgram.XamlGeneratedMain();
    }
}
