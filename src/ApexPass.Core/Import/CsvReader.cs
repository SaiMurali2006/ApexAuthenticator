using System.Text;
using System.Text.Unicode;

namespace ApexPass.Core;

// Goes through comma-separated rows in place, so nothing is copied before somebody asks for a field.
internal ref struct CsvReader(ReadOnlySpan<byte> file)
{
    // More than any format has. The rest of a longer row is only counted.
    public const int MaxColumns = 32;

    private readonly record struct Field(int Start, int Length, bool HasQuotes);

    private readonly ReadOnlySpan<byte> _file = file;
    private readonly Field[] _fields = new Field[MaxColumns];
    private ReadOnlySpan<byte> _row;
    private int _next;
    private bool _hasStrayText;

    public int Count { get; private set; }
    public bool IsEmpty { get; private set; }

    // The quotes went wrong and line breaks may have ended up inside a field. How many rows are affected can't be told.
    public bool IsLost { get; private set; }

    // Half a character, a zero byte or text behind a closing quote.
    public readonly bool IsBroken => _hasStrayText || _row.Contains((byte)0) || !Utf8.IsValid(_row);

    public bool Read()
    {
        if (_next >= _file.Length) return false;

        (Count, IsEmpty, IsLost, _hasStrayText) = (0, true, false, false);
        var start = _next;
        while (true)
        {
            _next = ReadField(_next);
            if (_next == _file.Length || _file[_next] != ',') break;
            _next++;
        }
        _row = _file[start.._next];
        IsLost |= _hasStrayText && _row.ContainsAny("\r\n"u8);

        if (_file[_next..].StartsWith("\r\n"u8)) _next += 2;
        else if (_next < _file.Length) _next++;
        return true;
    }

    // An exact copy. Empty for a column the row or the file doesn't have.
    public readonly byte[] Bytes(int column)
    {
        if (column < 0 || column >= Math.Min(Count, MaxColumns)) return [];
        var field = _fields[column];
        var raw = _file.Slice(field.Start, field.Length);
        if (!field.HasQuotes) return raw.ToArray();

        var copy = new byte[raw.Length - raw.Count((byte)'"') / 2];
        for (int from = 0, to = 0; from < raw.Length; from++)
        {
            copy[to++] = raw[from];
            // The second of two quotes.
            if (raw[from] == '"') from++;
        }
        return copy;
    }

    public readonly string Text(int column) => Encoding.UTF8.GetString(Bytes(column));

    // Returns where the field ends: at a comma, a line break or the end of the file.
    private int ReadField(int start)
    {
        if (start == _file.Length || _file[start] != '"')
        {
            var end = EndFrom(start);
            Add(start, end, hasQuotes: false);
            return end;
        }

        start++;
        var quote = start;
        var hasQuotes = false;
        while (true)
        {
            var distance = _file[quote..].IndexOf((byte)'"');
            if (distance < 0)
            {
                IsLost = true;
                Add(start, _file.Length, hasQuotes);
                return _file.Length;
            }
            quote += distance;
            if (quote + 1 == _file.Length || _file[quote + 1] != '"') break;
            hasQuotes = true;
            quote += 2;
        }
        Add(start, quote, hasQuotes);
        var next = EndFrom(quote + 1);
        _hasStrayText |= next > quote + 1;
        return next;
    }

    private readonly int EndFrom(int start) => _file[start..].IndexOfAny(",\r\n"u8) is >= 0 and var distance ? start + distance : _file.Length;

    private void Add(int start, int end, bool hasQuotes)
    {
        if (Count < MaxColumns) _fields[Count] = new Field(start, end - start, hasQuotes);
        IsEmpty &= start == end;
        Count++;
    }
}
