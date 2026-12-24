# Apex.Vault

The encrypted file. Read this module first when you want to know whether an Apex app is safe: every key, password and stored secret goes through here.

It doesn't know what an app keeps in the vault, or which system it runs on.

## What it promises

- What is on disk can't be read or changed without the master password, the recovery phrase or the quick unlock signature.
- One app of the family can't open the files of another, even with the same password.
- A save is all or nothing. A crash or a full disk leaves the old file.
- Locking wipes every key and secret from memory.
- A damaged file is reported and kept. It is never overwritten.

How the file is built, byte by byte: [docs/vault-format.md](../../docs/vault-format.md).

## Read it in this order

| File | What it does |
| --- | --- |
| `Format/VaultCrypto.cs` | All cryptography. Argon2id, HKDF, X25519 and XChaCha20-Poly1305 come from NSec (libsodium). |
| `Format/VaultFile.cs`, `Format/VaultFormat.cs` | The JSON around the ciphertext, and the limits checked before any value from disk is used |
| `Format/PayloadCodec.cs` | The decrypted content: padding, and checks on every item read back |
| `Format/AtomicFile.cs` | Write to a temporary file, flush, replace |
| `VaultSession.cs` | The keys while the vault is open, and their end |
| `Vault.cs`, `IVault.cs` | What an app can do with a vault |
| `RecoveryPhrase.cs`, `PasswordStrength.cs`, `UnlockBackoff.cs` | The 12 words, the password rating, and the wait after wrong guesses |

## Use it

```csharp
var vault = new Vault<Note>("ApexNotes", folder, new NoteItems());
vault.Create("a long master password");
vault.AddRange([new Note { Title = "Door", Text = "4271"u8.ToArray() }]);
vault.Lock();
```

- The name is part of the encryption. Changing it later makes every existing file unreadable.
- `NoteItems` is a `VaultItems<Note>`. It says which fields are secret, how to copy an item and what a valid one looks like. [samples/ApexSample/Note.cs](../../samples/ApexSample/Note.cs) is a complete one.
- A secret is always a `byte[]`, never a `string`, because a string can't be wiped.
- `RecoveryPhrase.AllWords` is the public list of 2048 words that phrases are drawn from. An app can make passphrases with it.
- A vault isn't thread-safe and some calls are slow on purpose. Go through `VaultRunner` in [Apex.App](../Apex.App/README.md).

## Change it

- `tests/Apex.Vault.Tests` and the stored files in `tests/ApexAuth.Core.Tests/GoldenVault.cs` must keep passing. Never regenerate a stored file: if one stops opening, real vaults have stopped opening.
- A new way to unlock is a new key slot with its own text for HKDF and associated data. A changed layout is a new version number, and the old version must still open.

## What it builds on

| Module or package | For |
| --- | --- |
| NSec.Cryptography | The algorithms, from libsodium |

## What it may touch

| What | For |
| --- | --- |
| Files | The vault, its backups, and old copies in the vault's folder |
| Cryptography | Described above |

## Check it

```powershell
dotnet test tests/Apex.Vault.Tests
```
