using Apex.Vault;

namespace ApexSample;

public sealed class Note
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    // UTF-8. Bytes, so the vault can wipe them when it locks.
    public byte[] Text { get; set; } = [];
}

public sealed class NoteItems : VaultItems<Note>
{
    public override Guid IdOf(Note item) => item.Id;
    public override IEnumerable<byte[]> SecretsOf(Note item) => [item.Text];
    public override Note Copy(Note item, Guid id) => new() { Id = id, Title = item.Title, Text = item.Text.ToArray() };
    public override void Assign(Note target, Note source) => (target.Title, target.Text) = (source.Title, source.Text);
    public override bool AreSame(Note a, Note b) => a.Title == b.Title && a.Text.AsSpan().SequenceEqual(b.Text);

    public override int HashOf(Note item)
    {
        var hash = new HashCode();
        hash.Add(item.Title);
        hash.AddBytes(item.Text);
        return hash.ToHashCode();
    }

    public override void Validate(Note item)
    {
        if (string.IsNullOrWhiteSpace(item.Title) || item.Text is null) throw new ArgumentException("A note needs a title.");
    }
}
