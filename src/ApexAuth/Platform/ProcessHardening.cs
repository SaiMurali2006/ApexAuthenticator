namespace ApexAuth.Platform;

public static class ProcessHardening
{
    // Keeps process memory out of Windows Error Reporting dumps and restricts DLL search to safe directories.
    public static void Apply() => throw new NotImplementedException();
}
