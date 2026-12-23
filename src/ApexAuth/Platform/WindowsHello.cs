using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Security.Credentials;
using Windows.Storage.Streams;

namespace ApexAuth.Platform;

public static class WindowsHello
{
    // A test vault must not replace the credential of the real one.
    private static readonly string CredentialName = AppEnvironment.IsDefaultDirectory ? "ApexAuth" : "ApexAuth.Test";
    private const string PromptClass = "Credential Dialog Xaml Host";
    private const int PromptAttempts = 50, PromptDelayMilliseconds = 100;

    public static async Task<bool> IsAvailableAsync()
    {
        try { return await KeyCredentialManager.IsSupportedAsync(); }
        catch (Exception) { return false; }
    }

    // Creates (replacing) the app's Hello credential and signs the challenge. Null when the user cancels or it fails.
    public static async Task<byte[]?> EnrollAsync(byte[] challenge, nint owner)
    {
        try
        {
            var created = await PromptAsync(() => KeyCredentialManager.RequestCreateAsync(CredentialName, KeyCredentialCreationOption.ReplaceExisting), owner);
            if (created.Status != KeyCredentialStatus.Success) return null;
            if (await SignAsync(created.Credential, challenge, owner) is { } signature) return signature;
        }
        catch (Exception) { }
        await RemoveAsync();
        return null;
    }

    public static async Task<byte[]?> SignAsync(byte[] challenge, nint owner)
    {
        try
        {
            var opened = await KeyCredentialManager.OpenAsync(CredentialName);
            return opened.Status == KeyCredentialStatus.Success ? await SignAsync(opened.Credential, challenge, owner) : null;
        }
        catch (Exception) { return null; }
    }

    // Also succeeds when there is no credential.
    public static async Task RemoveAsync()
    {
        try { await KeyCredentialManager.DeleteAsync(CredentialName); }
        catch (Exception) { }
    }

    private static async Task<byte[]?> SignAsync(KeyCredential credential, byte[] challenge, nint owner)
    {
        var signed = await PromptAsync(() => credential.RequestSignAsync(challenge.AsBuffer()), owner);
        return signed.Status == KeyCredentialStatus.Success ? TakeBytes(signed.Result) : null;
    }

    // The vault key is derived from the signature, so the system's copy must not linger.
    private static byte[] TakeBytes(IBuffer buffer)
    {
        var bytes = buffer.ToArray();
        new byte[bytes.Length].CopyTo(buffer);
        return bytes;
    }

    // Unpackaged apps cannot parent the Hello prompt, and Windows may open it behind their window, so it is raised by hand.
    private static async Task<T> PromptAsync<T>(Func<IAsyncOperation<T>> start, nint owner)
    {
        Native.SetForegroundWindow(owner);
        var result = start().AsTask();
        for (var attempt = 0; attempt < PromptAttempts && !result.IsCompleted; attempt++)
        {
            var prompt = Native.FindWindowW(PromptClass, null);
            if (prompt != 0)
            {
                Native.SetForegroundWindow(prompt);
                break;
            }
            await Task.WhenAny(result, Task.Delay(PromptDelayMilliseconds));
        }
        return await result;
    }
}
