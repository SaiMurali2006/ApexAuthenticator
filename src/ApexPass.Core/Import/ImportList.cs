namespace ApexPass.Core;

// What was read so far. Without Finish everything in it is wiped, because then reading failed half way.
internal sealed class ImportList(string source) : IDisposable
{
    private readonly List<Entry> _entries = [];
    private readonly SortedDictionary<LeftOutKind, List<string>> _leftOut = [];
    private int _unreadable;
    private bool _finished;

    public bool IsPartial { get; init; }

    public void Add(Entry entry, IEnumerable<LeftOutKind> leftOut)
    {
        _entries.Add(entry);
        foreach (var kind in leftOut) LeaveOut(kind, entry.Title);
        CheckCount();
    }

    // Those count towards the limit too, so a file full of rubbish ends early.
    public void AddUnreadable(string name)
    {
        _unreadable++;
        LeaveOut(LeftOutKind.Unreadable, name);
        CheckCount();
    }

    public ImportedFile Finish()
    {
        _finished = true;
        return new ImportedFile(source, _entries, [.. _leftOut.Select(kind => new LeftOut(kind.Key, kind.Value))]) { IsPartial = IsPartial };
    }

    public void Dispose()
    {
        if (!_finished) _entries.ForEach(ImportedFile.Wipe);
    }

    private void LeaveOut(LeftOutKind kind, string name)
    {
        if (!_leftOut.TryGetValue(kind, out var names)) _leftOut[kind] = names = [];
        names.Add(name);
    }

    private void CheckCount()
    {
        if (_entries.Count + _unreadable > ImportLimits.MaxEntries) throw ImportProblem.TooMany();
    }
}
