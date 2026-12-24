namespace ApexPass.Core;

// What was read so far. Without Finish everything in it is wiped, because then reading failed half way.
internal sealed class ImportList(string source) : IDisposable
{
    private readonly List<Entry> _entries = [];
    private int _unreadable, _codes;
    private bool _finished;

    // Null stands for something that couldn't be read. Those count towards the limit too, so a file full of rubbish ends early.
    public void Add(Entry? entry, bool hadCode)
    {
        if (entry is null) _unreadable++;
        else _entries.Add(entry);
        if (entry is not null && hadCode) _codes++;
        if (_entries.Count + _unreadable > ImportLimits.MaxEntries) throw ImportProblem.TooMany();
    }

    public ImportedFile Finish()
    {
        _finished = true;
        return new ImportedFile(source, _entries, _unreadable, _codes);
    }

    public void Dispose()
    {
        if (!_finished) _entries.ForEach(ImportedFile.Wipe);
    }
}
