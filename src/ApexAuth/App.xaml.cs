using ApexAuth.Platform;
using Microsoft.UI.Xaml;

namespace ApexAuth;

public partial class App : Application
{
    private AppHost? _host;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ProcessHardening.Apply();
        if (!SingleInstance.TryAcquire()) { Exit(); return; }
        _host = new AppHost();
        _host.Start();
    }
}
