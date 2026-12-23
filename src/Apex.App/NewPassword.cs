using Apex.Vault;

namespace Apex.App;

public static class NewPassword
{
    // Null when the password may be used, otherwise what to change.
    public static string? FindProblem(string password, string repeated)
    {
        if (password.Length < IVault.MinPasswordLength) return $"Use at least {IVault.MinPasswordLength} characters.";
        if (PasswordStrength.Evaluate(password) is { Level: < StrengthLevel.Good } weak) return $"That password is too easy to guess. {weak.Hint}";
        return password == repeated ? null : "The two passwords don't match.";
    }
}
