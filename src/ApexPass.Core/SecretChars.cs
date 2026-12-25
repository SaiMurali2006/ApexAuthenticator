using System.Text;

namespace ApexPass.Core;

// A secret as text for a moment, without a string, which couldn't be wiped.
public static class SecretChars
{
    public static TResult Read<TResult>(byte[] secret, Func<ReadOnlySpan<char>, TResult> read)
    {
        var text = new char[Encoding.UTF8.GetCharCount(secret)];
        try
        {
            Encoding.UTF8.GetChars(secret, text);
            return read(text);
        }
        finally
        {
            Array.Clear(text);
        }
    }
}
