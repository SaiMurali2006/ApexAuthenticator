namespace ApexAuth.Core.Security;

public enum StrengthLevel { TooShort, Weak, Fair, Good, Strong }

public readonly record struct StrengthResult(StrengthLevel Level, double Bits, string Hint);

// Offline estimate; penalises repeats, sequences, keyboard runs and common passwords.
public static class PasswordStrength
{
    public static StrengthResult Evaluate(string password) => throw new NotImplementedException();
}
