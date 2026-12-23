namespace ApexAuth.Platform;

public static class WindowsHello
{
    public static Task<bool> IsAvailableAsync() => throw new NotImplementedException();
    // Creates (replacing) the app's Hello credential and signs the challenge. Null when the user cancels or it fails.
    public static Task<byte[]?> EnrollAsync(byte[] challenge, nint owner) => throw new NotImplementedException();
    public static Task<byte[]?> SignAsync(byte[] challenge, nint owner) => throw new NotImplementedException();
    public static Task RemoveAsync() => throw new NotImplementedException();
}
