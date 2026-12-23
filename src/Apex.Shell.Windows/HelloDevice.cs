using Apex.App;
using Apex.Platform;

namespace Apex.Shell;

// Windows Hello as the shared code sees it. `window` is what its prompt belongs to.
internal sealed class HelloDevice(string credentialName, Func<nint> window) : IQuickUnlockDevice
{
    private readonly WindowsHello _hello = new(credentialName);

    public string Name => "Windows Hello";
    public Task<bool> IsAvailableAsync() => WindowsHello.IsAvailableAsync();
    public Task<byte[]?> EnrollAsync(byte[] challenge) => _hello.EnrollAsync(challenge, window());
    public Task<byte[]?> SignAsync(byte[] challenge) => _hello.SignAsync(challenge, window());
    public Task RemoveAsync() => _hello.RemoveAsync();
}
