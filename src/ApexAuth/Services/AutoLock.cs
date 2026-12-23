using Microsoft.UI.Xaml;

namespace ApexAuth.Services;

// Fires Elapsed after AutoLockMinutes without pointer or key input in the window, hidden or visible.
public sealed class AutoLock(SettingsService settings)
{
    public event Action? Elapsed { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    public void Attach(UIElement root) => throw new NotImplementedException();
    public void Start() => throw new NotImplementedException();
    public void Stop() => throw new NotImplementedException();
    public SettingsService Settings => settings;
}
