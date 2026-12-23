# Plan: sync between devices

**Nothing on this page is built.** Today no app of the family can open a network connection. This is the plan for the APEX server and for sharing vaults between devices, so that the modules grow in the right direction.

## The one rule

The server never learns anything it could use. It stores locked boxes. Only your devices have the keys. Someone who steals the whole server gets nothing they can read.

What the server would still see: that an account exists, how many boxes it has, their rounded sizes, when they change, and the internet address of each device.

## Pieces

| Piece | Job | Network |
| --- | --- | --- |
| `Apex.Sync` | What changed, merging, locking and unlocking single items. Pure calculation, tested without a server. | no |
| `Apex.Sync.Http` | Sends and fetches boxes. The **only** module that may use the network. | yes |
| The APEX server | Keeps boxes, tells devices about new ones. A project of its own. | yes |
| A card in Settings | Turn sync on, see devices, remove one | no |

An app without `Apex.Sync.Http` can't go online, and `tests/Apex.Modules.Tests` keeps checking that no other module can. Sync is off until the user turns it on.

## Keys

- **Sync key:** 32 random bytes for each app, made on the first device and stored inside the vault. ApexAuth and ApexPass get different ones. The server never gets it.
- **Device keys:** every device makes its own key pairs. They sign its requests, so there is no server password that could be stolen or guessed.
- **Adding a device:** the new device shows a QR code with its public key. An existing device scans it, both show a short number to compare, and the existing device locks the sync key for the new one. Without another device, the recovery phrase does the same job.
- **Removing a device:** the others make a new sync key and lock everything again. The removed device keeps what it already had, and the app has to say so.
- The master password never leaves the device, not even as a hash. Each device can have its own.

## Items

Each item is locked on its own with XChaCha20-Poly1305. The associated data holds the app's name, the item's id and its revision, so the server can't swap boxes. Sizes are padded, as in the vault file.

| Situation | What happens |
| --- | --- |
| Changed on one device | The newer revision wins |
| Changed on two devices at once | Both versions are kept and the user is asked. No password is ever silently lost. |
| Deleted | A small marker stays for a while, so another device doesn't bring the item back |
| Counter-based codes | The highest counter wins |
| Order of the list | The latest order wins |

The server could hide a change or send old boxes. Each device therefore remembers the newest revision it has seen, and a signed list of all items shows when something is missing.

## What the modules need first

- `Apex.Vault`: a place in the payload for the sync key, revisions and delete markers. That is payload version 3, and older files must still open.
- `VaultItems<T>`: a way to combine two versions of the same item.
- `Vault<T>`: one signal after each save, so sync knows there is something to send. `VaultRunner` already keeps sync and the user from working on the vault at the same time.
- `Apex.Qr` can already draw and read the pairing code.

## Two apps, one server

Passwords and 2-step codes protect each other because they are apart. If one unlocked app opened both, a thief would need only one key. So ApexAuth and ApexPass keep separate vaults, sync keys and unlocks, even with one APEX account.

## Order of work

1. `Apex.Sync` with tests: two pretend devices and a pretend server in memory that loses, repeats and reorders messages.
2. A review of the keys and the pairing by someone who didn't write it.
3. The server, and `Apex.Sync.Http`.
4. Pairing and the device list in the shell, so every app gets them.

## Questions for the owner

- Who runs the server and pays for it? Can people run their own?
- How does someone open an account: with an e-mail address, or without any personal data?
- What happens to boxes nobody has fetched for a year?
