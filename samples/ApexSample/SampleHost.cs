using Apex.App;
using Apex.Design;
using Apex.Shell;
using Apex.UI;
using Apex.Vault;

namespace ApexSample;

// A whole app of the family: a name, a mark, what the vault holds and one view.
// The lock screen, Settings, backups, recovery phrase, Windows Hello, tray icon and auto-lock come with the shell.
public sealed class SampleHost() : AppShell<Note>(Identity, new DotMark(), new Vault<Note>(Identity.Name, Identity.DataDirectory, new NoteItems()))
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

    private sealed class DotMark : AppMark
    {
        public override string PathData => "M16,8 A8,8 0 1 1 15.99,8 Z";

        protected override Func<float, float, bool> Shape(float margin, float side)
        {
            float center = margin + side / 2, radius = side * 0.267f;
            return (x, y) => (x - center) * (x - center) + (y - center) * (y - center) <= radius * radius;
        }
    }
}
