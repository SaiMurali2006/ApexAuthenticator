namespace Apex.Vault;

// What an app tells the vault about the things it keeps. The vault knows nothing else about them.
// Items are plain classes that System.Text.Json can write and read. A secret must be a byte[], never a string: only an array can be wiped.
public abstract class VaultItems<T> where T : class
{
    // Name of the list in the encrypted JSON. Part of the file format, so it can't change once an app is in use.
    public virtual string ListName => "items";

    public abstract Guid IdOf(T item);

    // Every secret the item holds. The vault wipes these arrays when it locks.
    public abstract IEnumerable<byte[]> SecretsOf(T item);

    // A full copy under the given id, with secret arrays of its own.
    public abstract T Copy(T item, Guid id);

    // Gives `target` every field of `source` except the id. Secret arrays are shared, not copied.
    public abstract void Assign(T target, T source);

    // Throws ArgumentException for an item that couldn't be used after reading it back. Runs before every save and after every read.
    public abstract void Validate(T item);

    // Items that count as the same when adding or importing; the second one is skipped.
    public abstract bool AreSame(T a, T b);

    // The same number for items that are the same. Built from everything AreSame looks at, secrets too:
    // otherwise a file with thousands of similar items is slow to import, and locking has to wait for it.
    public abstract int HashOf(T item);

    // Reads the app's version 1 files, from before this format. Null when the app never had any. The vault wipes the result.
    public virtual IReadOnlyList<T>? OpenVersion1(byte[] file, string password) => null;
}
