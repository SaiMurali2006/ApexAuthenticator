using Apex.Vault;

namespace ApexPass.Core;

internal sealed class EntryItems : VaultItems<Entry>
{
    public override string ListName => "entries";
    public override Guid IdOf(Entry entry) => entry.Id;
    public override IEnumerable<byte[]> SecretsOf(Entry entry) => throw new NotImplementedException();
    public override Entry Copy(Entry entry, Guid id) => throw new NotImplementedException();
    public override void Assign(Entry target, Entry source) => throw new NotImplementedException();
    public override void Validate(Entry entry) => throw new NotImplementedException();
    public override bool AreSame(Entry a, Entry b) => throw new NotImplementedException();
}
