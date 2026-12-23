using Apex.Shell;
using Microsoft.UI.Xaml;

namespace ApexSample;

public partial class App : Application
{
    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args) => AppShell.Launch(this, SampleHost.Identity, () => new SampleHost());
}
