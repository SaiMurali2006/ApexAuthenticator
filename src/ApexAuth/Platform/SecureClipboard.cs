namespace ApexAuth.Platform;

// Copies codes flagged to skip clipboard history, cloud clipboard and monitors; clears after ClearAfter only if still ours.
public sealed class SecureClipboard : IDisposable
{
    public static readonly TimeSpan ClearAfter = TimeSpan.FromSeconds(30);
    public bool Copy(string code) => throw new NotImplementedException();
    public void ClearIfOurs() => throw new NotImplementedException();
    public void Dispose() => throw new NotImplementedException();
}
