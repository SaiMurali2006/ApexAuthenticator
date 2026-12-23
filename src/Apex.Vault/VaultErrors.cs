namespace Apex.Vault;

public sealed class WrongPasswordException() : Exception("That password isn't right.");
public sealed class WrongRecoveryPhraseException() : Exception("That recovery phrase doesn't fit here. Check that it's the right one.");

public sealed class VaultCorruptException(string message, Exception? inner = null) : Exception(message, inner)
{
    // Nothing is wrong with the file; this build is too old for it.
    public bool NeedsUpdate { get; private init; }

    public static VaultCorruptException Damaged(string app, Exception? inner = null) => new($"This file is damaged or isn't an {app} vault.", inner);

    public static VaultCorruptException TooNew(string app) => new($"This vault was made by a newer version of {app}. Update the app to open it.") { NeedsUpdate = true };
}

public sealed class VaultLockedException() : InvalidOperationException("The vault is locked.");
