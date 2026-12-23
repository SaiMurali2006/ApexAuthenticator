using Apex.Vault;

namespace Apex.App;

// Sentences every app of the family uses. Short, plain, and an error says what to do next. Never put a secret in one.
public static class UserText
{
    private const int PlainIoError = unchecked((int)0x80131620);

    public static string Describe(Exception ex) => ex switch
    {
        WrongPasswordException or WrongRecoveryPhraseException or VaultCorruptException => ex.Message,
        VaultLockedException => "The vault is locked. Unlock it and try again.",
        UnauthorizedAccessException => "The system blocked access to the file. Check its permissions and try again.",
        // Raised by our own code, with a message for the user. System errors carry their own codes and wording.
        IOException { HResult: PlainIoError } => ex.Message,
        IOException => "The file couldn't be read or written. Check the disk and try again.",
        OutOfMemoryException => "There isn't enough free memory. Close some apps and try again.",
        _ => "Something went wrong. Try again."
    };

    public static string NotSaved(Exception ex) => $"The change wasn't saved. {Describe(ex)}";

    public static string Describe(StrengthLevel level) => level switch
    {
        StrengthLevel.TooShort => "Too short",
        StrengthLevel.Weak => "Weak",
        StrengthLevel.Fair => "Fair",
        StrengthLevel.Good => "Good",
        _ => "Strong"
    };

    // `item` is AppIdentity.Item.
    public static string Describe(ImportResult result, string item) => (result.Added, result.Skipped) switch
    {
        (0, 0) => "There was nothing to add.",
        (0, 1) => $"That {item} is already in your list.",
        (0, _) => $"Those {item}s are already in your list.",
        (1, 0) => $"{char.ToUpperInvariant(item[0])}{item[1..]} added.",
        (var added, 0) => $"{added} {item}s added.",
        var (added, skipped) => $"{added} added, {skipped} already in your list."
    };
}
