using Apex.App;
using Apex.Design;
using Apex.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace Apex.Shell;

public sealed partial class ShellWindow : Window
{
    public ShellWindow(AppIdentity app, AppMark mark)
    {
        InitializeComponent();
        Title = AppName.Text = app.Name;
        Mark.Mark = mark;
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
    public Panel ContentRoot => Root;
    public UIElement? View => ViewHost.Child;

    public void Show(UIElement view, double fromY = Motion.RiseBy)
    {
        if (ViewHost.Child == view) return;
        ViewHost.Child = view;
        Springs.Enter(view, fromY);
    }

    public void PlayEntrance() => Springs.Enter(Root, Motion.WindowRiseBy, Motion.WindowGrowFrom);

    public void ShowToast(string message, ToastKind kind) => Toasts.Show(message, kind);
}
