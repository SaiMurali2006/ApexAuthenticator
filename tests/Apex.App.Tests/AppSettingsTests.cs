using Apex.Design;

namespace Apex.App.Tests;

public sealed class AppSettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("apex-app-test-").FullName;

    private AppSettings Loaded()
    {
        var settings = new AppSettings(_dir, "#1FB6A8");
        settings.Load();
        return settings;
    }

    private static (ThemeChoice, string, int) Values(AppSettings settings) => (settings.Theme, settings.Accent, settings.AutoLockMinutes);

    [Fact]
    public void Choices_survive_a_restart()
    {
        var settings = Loaded();
        Assert.Equal((ThemeChoice.System, "#1FB6A8", 5), Values(settings));
        (settings.Theme, settings.Accent, settings.AutoLockMinutes) = (ThemeChoice.Dark, "ff6b81", 15);
        settings.Save();
        Assert.Equal((ThemeChoice.Dark, "#FF6B81", 15), Values(Loaded()));
        Assert.Equal(["settings.json"], Directory.GetFileSystemEntries(_dir).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("""{"Theme":"Neon","Accent":"red","AutoLockMinutes":7}""")]
    [InlineData("""{"Theme":3,"Accent":3,"AutoLockMinutes":"5"}""")]
    [InlineData("""{"Theme":"99","Accent":"\ud800","AutoLockMinutes":99999999999}""")]
    public void Nonsense_becomes_the_defaults(string content)
    {
        File.WriteAllText(Path.Combine(_dir, "settings.json"), content);
        Assert.Equal((ThemeChoice.System, "#1FB6A8", 5), Values(Loaded()));
    }

    [Fact]
    public void The_first_apps_theme_file_still_counts()
    {
        File.WriteAllText(Path.Combine(_dir, "theme.json"), """{"Mode":"light","Accent":"#3D8BFF"}""");
        Assert.Equal((ThemeChoice.Light, "#3D8BFF", 5), Values(Loaded()));
    }

    [Fact]
    public void A_failed_save_is_quiet()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "settings.json"));
        Loaded().Save();
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
