namespace ApexAuth.Core.Vault;

public sealed class WrongPasswordException() : Exception("That password isn't right.");
public sealed class WrongRecoveryPhraseException() : Exception("That recovery phrase doesn't fit here. Check that it's the right one.");
public sealed class VaultCorruptException(string message, Exception? inner = null) : Exception(message, inner)
{
    // Nothing is wrong with the file; this build is too old for it.
    public bool NeedsUpdate => Message == VaultFile.NewerMessage;
}

public sealed class VaultLockedException() : InvalidOperationException("The vault is locked.");

public enum VaultState { Missing, Locked, Unlocked }

public readonly record struct ImportResult(int Added, int Skipped);
