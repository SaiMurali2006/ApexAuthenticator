using Apex.Shell;
using ApexPass.Core;
using ApexPass.Views;

namespace ApexPass;

// What ApexPass adds to the shared shell: the list of entries, the generator, the check-up and importing.
public sealed class AppHost() : AppShell<Entry>(ApexPassApp.Identity, ApexPassApp.Mark, EntryVault.In(ApexPassApp.Identity.DataDirectory))
{
    protected override IHomeView CreateHome() => new HomeView(this);
}
