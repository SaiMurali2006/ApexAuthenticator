using Apex.Shell;
using Microsoft.UI.Xaml.Controls;

namespace ApexPass.Views;

public sealed partial class HomeView : UserControl, IHomeView
{
    private readonly AppHost _host;

    public HomeView(AppHost host)
    {
        InitializeComponent();
        _host = host;
    }

    public void SetActive(bool visible) => Root.Tag = visible ? _host : null;

    public bool GoBack() => false;
}
