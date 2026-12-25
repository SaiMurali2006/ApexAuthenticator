# ApexPass.Core

What makes ApexPass ApexPass, on any system: its name and mark, what an entry is, how entries are checked, found, generated, imported and looked over.

## What it promises

- Nothing here goes online. Passwords are checked on the device only.
- Secrets are bytes that the vault can wipe. Titles, user names, websites and folders are plain text inside the encrypted vault.

## Read it in this order

| File | What it does |
| --- | --- |
| `ApexPassApp.cs` | Name, words and the keyhole in the mark |
| `Entry.cs` | A login, a card or a note: the format inside the vault |
| `EntryVault.cs`, `EntryItems.cs` | Entries in an `Apex.Vault` |
| `EntryForm.cs` | Checks what someone typed |
| `EntrySearch.cs` | Which entries match a search and a filter, and their order |
| `PasswordGenerator.cs` | New passwords and passphrases |
| `PasswordHealth.cs` | Weak, reused and old passwords, and how many have an unknown age |
| `SecretChars.cs` | A secret as text for a moment, without leaving a copy |
| `EntryImport.cs`, `Import/` | Files from browsers and Bitwarden, what had to stay out, and what to say about it (`ImportText.cs`) |

## What it builds on

| Module or package | For |
| --- | --- |
| Apex.App | The app's identity |
| Apex.Design | The base of the mark |
| Apex.Vault | The encrypted file |

## What it may touch

Nothing.

## Check it

```powershell
dotnet test tests/ApexPass.Core.Tests
```
