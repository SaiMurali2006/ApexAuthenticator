using ApexAuth.Core.Vault;
using ApexAuth.Platform;
using ApexAuth.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth;

public enum ToastKind { Info, Success, Error }

// Owns every long-lived object. Views receive this instance; nothing else is global.
public sealed class AppHost
{
    public VaultService Vault { get; }
    public SettingsService Settings { get; }
    public ThemeService Theme { get; }
    public SecureClipboard Clipboard { get; }
    public AutoLock AutoLock { get; }
    public MainWindow Window { get; }

    public AppHost() => throw new NotImplementedException();

    public void Start() => throw new NotImplementedException();
    public nint Hwnd => throw new NotImplementedException();

    // Navigation: the window shows one view at a time. Show* methods animate the change.
    public void ShowLock() => throw new NotImplementedException();
    public void ShowVault() => throw new NotImplementedException();
    public void ShowSettings() => throw new NotImplementedException();

    // Clears the clipboard if it holds our code, wipes the vault, returns to the lock view. Does not raise a hidden window.
    public void LockVault() => throw new NotImplementedException();
    public void HideToTray() => throw new NotImplementedException();
    public void ShowFromTray() => throw new NotImplementedException();
    public void Exit() => throw new NotImplementedException();

    public void Toast(string message, ToastKind kind = ToastKind.Info) => throw new NotImplementedException();
    public Task<bool> ConfirmAsync(string title, string message, string confirmText, bool destructive) => throw new NotImplementedException();
    // Null when cancelled.
    public Task<string?> AskPasswordAsync(string title, string message, bool isNew) => throw new NotImplementedException();
    public Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog) => throw new NotImplementedException();
}
