using Apex.Shell;
using ApexAuth.Core;
using Microsoft.UI.Xaml;

namespace ApexAuth;

public partial class App : Application
{
    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args) =>
        AppShell.Launch(this, ApexAuthApp.Identity, () => new AppHost());
}
