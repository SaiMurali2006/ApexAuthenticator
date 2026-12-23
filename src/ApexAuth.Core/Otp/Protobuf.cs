using System.Text;

namespace ApexAuth.Core.Otp;

internal enum WireType { Varint = 0, Fixed64 = 1, Bytes = 2, Fixed32 = 5 }

// The few protobuf features GoogleMigration needs. Input is hostile: every method returns false instead of reading past the end.
internal ref struct ProtoReader(ReadOnlySpan<byte> data)
{
    private ReadOnlySpan<byte> _rest = data;

    public readonly bool AtEnd => _rest.IsEmpty;

    public bool TryReadTag(out uint field, out WireType wire)
    {
        field = 0;
        wire = default;
        if (!TryReadVarint(out var tag) || tag > uint.MaxValue) return false;
        field = (uint)(tag >> 3);
        wire = (WireType)(tag & 7);
        // Group wire types are obsolete, so nothing valid contains them.
        return field != 0 && wire is WireType.Varint or WireType.Fixed64 or WireType.Bytes or WireType.Fixed32;
    }

    public bool TryReadVarint(out ulong value)
    {
        value = 0;
        for (var i = 0; i < 10 && i < _rest.Length; i++)
        {
            var part = _rest[i];
            // The tenth byte holds only bit 63.
            if (i == 9 && part > 1) return false;
            value |= (ulong)(part & 0x7f) << (7 * i);
            if ((part & 0x80) != 0) continue;
            _rest = _rest[(i + 1)..];
            return true;
        }
        return false;
    }

    public bool TryReadBytes(out ReadOnlySpan<byte> value)
    {
        value = default;
        if (!TryReadVarint(out var length) || length > (ulong)_rest.Length) return false;
        value = _rest[..(int)length];
        _rest = _rest[(int)length..];
        return true;
    }

    public bool TrySkip(WireType wire) => wire switch
    {
        WireType.Varint => TryReadVarint(out _),
        WireType.Bytes => TryReadBytes(out _),
        WireType.Fixed64 => TryAdvance(8),
        _ => TryAdvance(4),
    };

    private bool TryAdvance(int count)
    {
        if (_rest.Length < count) return false;
        _rest = _rest[count..];
        return true;
    }
}

// Writes into a caller-sized buffer, so no copies of a secret are left behind by growth.
internal ref struct ProtoWriter(Span<byte> buffer)
{
    // Tag and length of a bytes field, or tag and value of a number field, never exceed this.
    public const int MaxFieldOverhead = 11;

    private readonly Span<byte> _buffer = buffer;
    private int _length;

    public readonly int Length => _length;

    // Zero is the default and is left out, as proto3 encoders do.
    public void WriteNumber(int field, long value)
    {
        if (value == 0) return;
        WriteVarint((ulong)field << 3);
        WriteVarint((ulong)value);
    }

    public void WriteBytes(int field, ReadOnlySpan<byte> value)
    {
        WriteBytesHeader(field, value.Length);
        value.CopyTo(_buffer[_length..]);
        _length += value.Length;
    }

    public void WriteText(int field, string value)
    {
        if (value.Length == 0) return;
        WriteBytesHeader(field, Encoding.UTF8.GetByteCount(value));
        _length += Encoding.UTF8.GetBytes(value, _buffer[_length..]);
    }

    private void WriteBytesHeader(int field, int length)
    {
        WriteVarint(((ulong)field << 3) | (uint)WireType.Bytes);
        WriteVarint((ulong)length);
    }

    private void WriteVarint(ulong value)
    {
        for (; value > 0x7f; value >>= 7) _buffer[_length++] = (byte)(value | 0x80);
        _buffer[_length++] = (byte)value;
    }
}
