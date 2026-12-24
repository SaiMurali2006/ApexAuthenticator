namespace ApexPass.Core;

// Entries whose passwords need attention. Worked out on the device; nothing is looked up anywhere.
public sealed record HealthReport(IReadOnlyList<Entry> Weak, IReadOnlyList<IReadOnlyList<Entry>> Reused, IReadOnlyList<Entry> Old, int Checked);

public static class PasswordHealth
{
    // Slow with many entries, so not for the UI thread.
    public static HealthReport Check(IReadOnlyList<Entry> entries, DateTime nowUtc) => throw new NotImplementedException();
}
