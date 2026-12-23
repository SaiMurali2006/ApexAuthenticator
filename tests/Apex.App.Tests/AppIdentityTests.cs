namespace Apex.App.Tests;

public sealed class AppIdentityTests
{
    private static readonly AppIdentity App = new("TestApp", "#7C73FF", "notes", "note");

    [Fact]
    public void Real_data_lives_in_the_users_own_folder_under_the_apps_name()
    {
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TestApp"), App.DataDirectory);
        Assert.Equal("TestApp", App.QuickUnlockName);
        Assert.False(App.AllowScreenCapture);
    }
}
