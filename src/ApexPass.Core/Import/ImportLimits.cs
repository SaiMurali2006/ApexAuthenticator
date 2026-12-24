namespace ApexPass.Core;

// Far more than a real export has. They keep a broken or hostile file from filling the vault.
internal static class ImportLimits
{
    public const int MaxFileSize = 32 * 1024 * 1024;
    public const int MaxEntries = 20_000;

    // Characters in a title, user name, folder or card holder. An address can carry a long query.
    public const int MaxNameLength = 1_000;
    public const int MaxWebsiteLength = 10_000;
    // Bytes.
    public const int MaxPasswordSize = 10_000;
    public const int MaxNotesSize = 100_000;

    public const int MaxWebsites = 100;
    public const int MaxOldPasswords = 100;
    public const int MaxCardDigits = 19;
    public const int MaxSecurityCodeDigits = 4;
}
