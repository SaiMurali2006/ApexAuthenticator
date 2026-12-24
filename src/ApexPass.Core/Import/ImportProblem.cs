namespace ApexPass.Core;

// Why a whole file can't be used. The user reads these sentences, so they never repeat anything from the file.
internal static class ImportProblem
{
    public static IOException Empty() => new("This file is empty. Export your passwords again and choose the new file.");
    public static IOException TooBig() => new($"This file is too big for a password export. Choose a file of at most {ImportLimits.MaxFileSize >> 20} MB.");
    public static IOException TooMany() => new(FormattableString.Invariant($"This file has more than {ImportLimits.MaxEntries:N0} entries. Split it into smaller files and import them one by one."));
    public static IOException Unknown() => new("ApexPass can't read this file. Choose a password export from Chrome, Edge, Brave, Opera, Firefox or Bitwarden.");
    public static IOException Damaged() => new("This file is damaged or incomplete. Export your passwords again and choose the new file.");
    public static IOException Encrypted() => new("This Bitwarden export is encrypted, so ApexPass can't read it. Export again in Bitwarden as JSON or CSV without encryption, and choose that file.");
}
