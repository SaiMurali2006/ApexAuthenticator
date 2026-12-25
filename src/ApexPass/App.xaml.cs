using Apex.Shell;
using ApexPass.Core;
using Microsoft.UI.Xaml;

namespace ApexPass;

public partial class App : Application
{
    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args) =>
        AppShell.Launch(this, ApexPassApp.Identity, () => new AppHost());
}
