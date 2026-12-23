namespace ApexAuth.Core.Vault;

public sealed class WrongPasswordException() : Exception("That password isn't right.");
public sealed class VaultCorruptException(string message, Exception? inner = null) : Exception(message, inner);
public sealed class VaultLockedException() : InvalidOperationException("The vault is locked.");

public enum VaultState { Missing, Locked, Unlocked }

public readonly record struct ImportResult(int Added, int Skipped);
