using System.Security.Cryptography;

namespace ApexPass.Core;

// Puts secret text together piece by piece and leaves no copy behind, also when it has to grow.
internal sealed class SecretBuffer(int limit) : IDisposable
{
    private byte[] _bytes = [];

    public int Length { get; private set; }

    // Throws FormatException above the limit.
    public void Append(ReadOnlySpan<byte> part)
    {
        if (part.Length > limit - Length) throw new FormatException("The text is too long.");
        if (Length + part.Length > _bytes.Length)
        {
            var bigger = new byte[Math.Max(Length + part.Length, _bytes.Length * 2)];
            _bytes.AsSpan(0, Length).CopyTo(bigger);
            CryptographicOperations.ZeroMemory(_bytes);
            _bytes = bigger;
        }
        part.CopyTo(_bytes.AsSpan(Length));
        Length += part.Length;
    }

    public byte[] ToArray() => _bytes[..Length];

    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(_bytes);
        Length = 0;
    }
}
