namespace ApexAuth.Platform;

public static class SingleInstance
{
    // False when another instance (keyed by data directory) already runs; that instance is told to show itself.
    public static bool TryAcquire() => throw new NotImplementedException();
    // Raised on a background thread when a second launch happened.
    public static event Action? ShowRequested { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
}
