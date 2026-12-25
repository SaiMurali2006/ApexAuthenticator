using Apex.App;
using Apex.Design;
using Apex.Shell;
using Apex.UI;
using Apex.Vault;

namespace ApexSample;

// A whole app of the family: a name, a mark, what the vault holds and one view.
// The lock screen, Settings, backups, recovery phrase, Windows Hello, tray icon and auto-lock come with the shell.
public sealed class SampleHost() : AppShell<Note>(Identity, new AppMark(Dot), new Vault<Note>(Identity.Name, Identity.DataDirectory, new NoteItems()))
{
    public static AppIdentity Identity { get; } = new("ApexSample", "#1FB6A8", "notes", "note");

    protected override IHomeView CreateHome() => new HomeView(this);

    protected override IReadOnlyList<SettingsCard> SettingsCards =>
        [new("Style guide", "Every style and control on one page. An app can add cards like this one to Settings.", "Open", ShowGuideAsync, NeedsItems: false)];

    private Task ShowGuideAsync()
    {
        ShowHome();
        (Window.View as HomeView)?.ShowGuide();
        return Task.CompletedTask;
    }

    // The sign in the shield. A real app shows what it is for.
    private const string Dot = "M18.6,19.6 C18.6,21.04 17.44,22.2 16,22.2 C14.56,22.2 13.4,21.04 13.4,19.6 C13.4,18.16 14.56,17 16,17 C17.44,17 18.6,18.16 18.6,19.6 Z";
}
