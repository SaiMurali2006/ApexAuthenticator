namespace ApexAuth.Platform;

public static class AppEnvironment
{
#if DEBUG
    public static string DataDirectory { get; } = Environment.GetEnvironmentVariable("APEXAUTH_DATA_DIR") ?? DefaultDirectory;
    public static bool AllowScreenCapture { get; } = Environment.GetEnvironmentVariable("APEXAUTH_ALLOW_CAPTURE") == "1";
#else
    public static string DataDirectory => DefaultDirectory;
    public static bool AllowScreenCapture => false;
#endif
    public static bool IsDefaultDirectory => DataDirectory == DefaultDirectory;
    private static string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ApexAuth");
}
