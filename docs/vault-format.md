# Vault file format

Version 3, used by every app of the family. The code is in `src/Apex.Vault/Format`. This page has enough detail to write a second program that opens a vault, which is a good way to check the first one.

`{app}` is the app's name, such as `ApexAuth`. It is part of every key and of everything that is authenticated, so one app can't open another app's files.

## The idea

- A random 32-byte **data key** encrypts the content.
- Up to three **key slots** each hold a copy of that data key, locked in a different way: password, Windows Hello, recovery phrase.
- Changing how you unlock only rewrites a slot. Changing the password also makes a new data key.

## The file

`data.vault` is JSON, at most 16 MiB. Binary values are Base64. Unknown and repeated fields are refused.

```jsonc
{
  "app": "ApexAuth",
  "version": 3,
  "slots": {
    "password": { "kdf": "argon2id", "memoryKiB": 262144, "passes": 4, "lanes": 1, "salt": "16 bytes", "nonce": "24 bytes", "wrappedKey": "48 bytes" },
    "hello":    { "kdf": "hkdf-sha256", "challenge": "…", "nonce": "24 bytes", "wrappedKey": "48 bytes" },
    "recovery": { "kdf": "x25519-hkdf-sha256", "publicKey": "32 bytes", "ephemeralKey": "32 bytes", "nonce": "24 bytes", "wrappedKey": "48 bytes" }
  },
  "payload": { "nonce": "24 bytes", "ciphertext": "a multiple of 1024 bytes, plus 16" }
}
```

`hello` and `recovery` are optional. Before anything slow runs, every length is checked, `memoryKiB` must be from 8 to 1048576 and `passes` from 1 to 16. A hostile file can't ask for endless memory or time.

## Encryption

Everything is encrypted with XChaCha20-Poly1305: 32-byte key, 24-byte random nonce, 16-byte tag at the end of the ciphertext.

**Associated data** is a list of fields. Each field is written as its length (4 bytes, little-endian) followed by its bytes. Texts are UTF-8. A number is a field of 4 bytes, little-endian.

| For | Fields |
| --- | --- |
| Payload | `{app}`, `payload`, file version |
| Password slot | `{app}`, `key slot`, 2, `password`, kdf, memoryKiB, passes, lanes, salt |
| Hello slot | `{app}`, `key slot`, 2, `hello`, kdf, challenge |
| Recovery slot | `{app}`, `key slot`, 3, `recovery`, kdf, publicKey, ephemeralKey |

The password and hello slots keep the number 2, because they move unchanged from version 2 files.

## The key for each slot

HKDF is HKDF-SHA256 with a 32-byte result.

| Slot | Input | HKDF salt | HKDF info |
| --- | --- | --- | --- |
| Password | Argon2id(password as UTF-8, salt, memory, passes, 1 lane), 32 bytes | empty | `{app} v2 password slot` |
| Hello | the Windows Hello signature of the challenge | challenge | `{app} v2 hello slot` |
| Recovery | X25519(ephemeral private key, publicKey) | ephemeralKey followed by publicKey | `{app} v3 recovery slot` |

The slot's key encrypts the 32-byte data key into `wrappedKey`.

**Recovery phrase.** Twelve words from the English BIP-39 list hold 128 random bits and a 4-bit checksum. The X25519 private key is HKDF(those 16 bytes, empty salt, `{app} v3 recovery phrase`). The file keeps only the public key, so the app can lock a new data key for the phrase while the words are on paper.

## The payload

Decrypted, the payload is JSON padded with spaces to a multiple of 1024 bytes, so its size hides the number of items.

```jsonc
{
  "version": 2,
  "recoveryKey": "the same 32 bytes as slots.recovery.publicKey, or absent",
  "accounts": [ … ]
}
```

The name of the list belongs to the app: `accounts` in ApexAuth, `entries` in ApexPass, `items` unless an app says otherwise.

`recoveryKey` must match the slot in the file. If it doesn't, the file counts as damaged. Without this check, someone who can change the file, but not open it, could write in their own public key and wait for the next password change to lock the new data key for them.

### An ApexAuth account

`id`, `issuer`, `name`, `secret` (Base64), `type` (`totp` or `hotp`), `algorithm` (`sha1`, `sha256` or `sha512`), `digits` (6 to 8), `period` (1 to 300), `counter`, `createdUtc`.

### An ApexPass entry

Every field is always there, also the ones that belong to another kind. Times are UTC in ISO 8601. Secrets are UTF-8 in Base64, so the app can wipe them from memory.

| Field | Content | At most |
| --- | --- | --- |
| `id` | A UUID | |
| `kind` | `login`, `card` or `note` | |
| `title`, `folder`, `user`, `holder` | Text | 1,000 characters each |
| `favourite` | `true` or `false` | |
| `notes` | Secret | 100,000 bytes |
| `password` | Secret | 10,000 bytes |
| `websites` | List of texts | 100, each 5,000 characters |
| `oldPasswords` | List of `password` (secret) and `replacedUtc`, newest first | 100. The app keeps 5 when a password changes. |
| `passwordChangedUtc` | When the password was last changed | The year 1 when nobody knows, as after some imports |
| `cardNumber` | Secret, digits | 19 digits |
| `securityCode` | Secret, digits | 4 digits |
| `expiry` | `MM/YY` or empty | |
| `createdUtc`, `changedUtc` | Times | |

## Backups

A backup is a vault file with a data key of its own. It has a password slot and, if the vault has one, a recovery slot. It never has a hello slot.

## Older versions

- **Version 2** has no recovery slot. It opens, and becomes version 3 on its next save.
- **Version 1** belongs to the first ApexAuth (scrypt, AES-128-CBC, HMAC-SHA256). It is only read. The original is kept as `data.v1.vault`.

## What this does not protect against

- Someone who controls your PC while the vault is open.
- An old copy of the file put back in place. It opens with the password it had then.
- A weak password. Argon2id makes each guess slow, not impossible.
- Losing the file. The recovery phrase opens a vault; it can't rebuild one.

## Changing the format

1. Add a new version number. Never change what an existing one means.
2. Keep opening every older version, and add a stored file for the new one to `tests/ApexAuth.Core.Tests/GoldenVault.cs` and `tests/ApexPass.Core.Tests/Fixtures`.
3. Never regenerate a stored file. If one stops opening, real vaults have stopped opening.
