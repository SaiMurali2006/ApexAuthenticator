namespace Apex.Vault.Tests;

public enum EntryKind { Plain, Locked }

// Stands in for whatever an app keeps in its vault.
public sealed class Entry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Note { get; set; } = "";
    public byte[] Secret { get; set; } = [];
    public EntryKind Kind { get; set; }
    public long Rank { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

internal sealed class EntryItems : VaultItems<Entry>
{
    public override Guid IdOf(Entry item) => item.Id;

    public override IEnumerable<byte[]> SecretsOf(Entry item) => [item.Secret];

    public override Entry Copy(Entry item, Guid id)
    {
        var copy = new Entry { Id = id };
        Assign(copy, item);
        copy.Secret = item.Secret.ToArray();
        return copy;
    }

    public override void Assign(Entry target, Entry source) =>
        (target.Title, target.Note, target.Secret, target.Kind, target.Rank, target.CreatedUtc) =
        (source.Title, source.Note, source.Secret, source.Kind, source.Rank, source.CreatedUtc);

    public override void Validate(Entry item)
    {
        if (item is not { Title: not null, Note: not null, Secret.Length: > 0, Rank: >= 0 } || !Enum.IsDefined(item.Kind)) throw new ArgumentException("Unusable entry.");
    }

    public override bool AreSame(Entry a, Entry b) => a.Kind == b.Kind && a.Secret.AsSpan().SequenceEqual(b.Secret);
}
