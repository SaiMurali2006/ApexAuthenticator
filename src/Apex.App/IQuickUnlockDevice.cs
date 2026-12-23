namespace Apex.App;

// Windows Hello, Touch ID or something like it: it proves who is there and hands out bytes that only this device can give.
// Methods return null or do nothing when the user cancels or it fails; they don't throw.
public interface IQuickUnlockDevice
{
    // As the user knows it, for sentences.
    string Name { get; }

    Task<bool> IsAvailableAsync();

    // Sets it up again from scratch. The answer must be secret, and the same each time for the same challenge,
    // because the vault makes a key from it. Where signatures differ every time, keep random bytes behind the check instead.
    Task<byte[]?> EnrollAsync(byte[] challenge);
    Task<byte[]?> SignAsync(byte[] challenge);

    // Also fine when nothing was set up.
    Task RemoveAsync();
}
