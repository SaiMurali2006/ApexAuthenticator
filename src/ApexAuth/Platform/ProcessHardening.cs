namespace ApexAuth.Platform;

public static class ProcessHardening
{
    private const uint SearchDefaultDirectories = 0x1000;
    private const uint NoHeapInCrashReports = 0x1;

    // Keeps process memory out of Windows Error Reporting dumps and restricts DLL search to safe directories.
    public static unsafe void Apply()
    {
        // Best effort: neither call fails on a Windows version we support. The application folder and System32
        // stay searchable; the current directory and PATH do not.
        Native.SetDefaultDllDirectories(SearchDefaultDirectories);
        uint flags = 0;
        Native.WerGetFlags(Native.GetCurrentProcess(), &flags);
        Native.WerSetFlags(flags | NoHeapInCrashReports);
    }
}
