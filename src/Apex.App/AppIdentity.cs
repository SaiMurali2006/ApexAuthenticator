namespace Apex.App;

// Who the app is, for its files, for the system and in shared sentences.
// Contents is what people open the app for ("codes"), Item is one thing in its list ("account").
public sealed record AppIdentity(string Name, string DefaultAccent, string Contents, string Item)
{
#if DEBUG
    // For tests by hand: APEXAUTH_DATA_DIR for an app called ApexAuth. Release builds ignore both.
    public string DataDirectory => Environment.GetEnvironmentVariable($"{Name.ToUpperInvariant()}_DATA_DIR") ?? DefaultDirectory;
    public bool AllowScreenCapture => Environment.GetEnvironmentVariable($"{Name.ToUpperInvariant()}_ALLOW_CAPTURE") == "1";
#else
    public string DataDirectory => DefaultDirectory;
    public bool AllowScreenCapture => false;
#endif

    // Names the key that Windows Hello keeps. A test vault must not replace the key of the real one.
    public string QuickUnlockName => DataDirectory == DefaultDirectory ? Name : Name + ".Test";

    private string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);
}
