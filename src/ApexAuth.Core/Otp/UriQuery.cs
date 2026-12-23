namespace ApexAuth.Core.Otp;

internal static class UriQuery
{
    // First non-empty value for `key` with percent-encoding and '+' decoded, or null.
    public static string? Find(ReadOnlySpan<char> query, string key)
    {
        var fragment = query.IndexOf('#');
        if (fragment >= 0) query = query[..fragment];

        while (!query.IsEmpty)
        {
            var next = query.IndexOf('&');
            var pair = next < 0 ? query : query[..next];
            query = next < 0 ? [] : query[(next + 1)..];

            var equals = pair.IndexOf('=');
            if (equals < 0 || !pair[..equals].Equals(key, StringComparison.OrdinalIgnoreCase)) continue;

            var value = Uri.UnescapeDataString(pair[(equals + 1)..].ToString().Replace('+', ' '));
            if (!string.IsNullOrWhiteSpace(value)) return value;
        }
        return null;
    }
}
