using System.Text;
using Apex.Vault;

namespace ApexPass.Core;

// Entries whose passwords need attention. Worked out on the device; nothing is looked up anywhere.
// UnknownAge counts passwords that are neither old nor recent, because they came from a file without dates.
public sealed record HealthReport(IReadOnlyList<Entry> Weak, IReadOnlyList<IReadOnlyList<Entry>> Reused, IReadOnlyList<Entry> Old, int UnknownAge, int Checked)
{
    public bool NothingToFix => Weak.Count + Reused.Count + Old.Count == 0;

    // What to say when there is nothing to fix.
    public string AllClear => (Checked, UnknownAge) switch
    {
        (0, _) => "There are no passwords in your list yet.",
        (1, 0) => "Your password is strong and recent.",
        (1, _) => "Your password is strong.",
        (_, 0) => $"All {Checked} passwords are strong, different and recent.",
        _ => $"All {Checked} passwords are strong and different."
    };

    // Null when every age is known.
    public string? AgeNote => UnknownAge switch
    {
        0 => null,
        1 => "The age of 1 password is unknown, because the file it came from has no dates.",
        _ => $"The age of {UnknownAge} passwords is unknown, because the file they came from has no dates."
    };
}

public static class PasswordHealth
{
    private const int OldAfterYears = 2;

    // Slow with many entries, so not for the UI thread.
    public static HealthReport Check(IReadOnlyList<Entry> entries, DateTime nowUtc)
    {
        // Everything below keeps this order. The id settles ties, so the same entries always give the same report.
        var logins = entries
            .Where(entry => entry is { Kind: EntryKind.Login, Password.Length: > 0 })
            .OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(entry => entry.User, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(entry => entry.Id)
            .ToList();
        var samePassword = logins.GroupBy(entry => entry.Password, new ByContent()).Select(group => group.ToList()).ToList();
        // Rating is the slow part.
        var weak = samePassword.AsParallel().Where(group => IsWeak(group[0].Password)).SelectMany(group => group).ToHashSet();
        var oldBefore = nowUtc.AddYears(-OldAfterYears);

        return new HealthReport(
            logins.FindAll(weak.Contains),
            samePassword.Where(group => group.Count > 1).OrderByDescending(group => group.Count).ToList(),
            logins.FindAll(entry => entry.PasswordChangedUtc != default && entry.PasswordChangedUtc < oldBefore),
            logins.Count(entry => entry.PasswordChangedUtc == default),
            logins.Count);
    }

    // The rating needs a string, which can't be wiped. It is never stored, so it is gone with the next clean-up of memory.
    private static bool IsWeak(byte[] password) => PasswordStrength.Evaluate(Encoding.UTF8.GetString(password)).Level < StrengthLevel.Good;

    private sealed class ByContent : IEqualityComparer<byte[]>
    {
        public bool Equals(byte[]? a, byte[]? b) => a.AsSpan().SequenceEqual(b);

        public int GetHashCode(byte[] password)
        {
            var hash = new HashCode();
            hash.AddBytes(password);
            return hash.ToHashCode();
        }
    }
}
