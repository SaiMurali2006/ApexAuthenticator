using ApexAuth.Motion;
using Microsoft.UI.Xaml;
using Windows.System;

namespace ApexAuth;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(Caption);
        // The title bar button and Alt+F4 both arrive here.
        AppWindow.Closing += (_, e) =>
        {
            if (AllowClose) return;
            e.Cancel = true;
            HideRequested?.Invoke();
        };
        Root.KeyDown += (_, e) =>
        {
            if (e.Key != VirtualKey.Escape || e.Handled) return;
            e.Handled = true;
            BackRequested?.Invoke();
        };
    }

    public event Action? HideRequested;
    public event Action? BackRequested;

    public bool AllowClose { get; set; }
    public FrameworkElement ContentRoot => Root;
    public UIElement? View => ViewHost.Child;

    public void Show(UIElement view, float fromY)
    {
        if (ViewHost.Child == view) return;
        ViewHost.Child = view;
        Springs.Enter(view, fromY);
    }

    public void PlayEntrance() => Springs.Enter(Root, 28, 0.96f);

    public void ShowToast(string message, ToastKind kind) => Toasts.Show(message, kind);
}
