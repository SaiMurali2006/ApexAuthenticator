namespace ApexPass.Core;

// Far more than a real export has. They keep a broken or hostile file from filling the vault. EntryItems has the limits of a single entry.
internal static class ImportLimits
{
    public const int MaxFileSize = 32 * 1024 * 1024;
    public const int MaxEntries = 20_000;
}
