using System.Security.Cryptography;

namespace Apex.Vault;

public static class QuickUnlock
{
    internal const int ChallengeSize = 32;

    // Random bytes for Windows Hello to sign. The vault stores them and derives a key from the signature.
    public static byte[] NewChallenge() => RandomNumberGenerator.GetBytes(ChallengeSize);
}
