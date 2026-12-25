# ApexAuth.Core

What makes ApexAuth ApexAuth, on any system: its name and mark, how accounts are kept in the vault, how they are added and found, and reading files from the first version.

## What it promises

- Every vault ever written by ApexAuth still opens. The stored files in `tests/ApexAuth.Core.Tests` prove it.
- Version 1 is only read, never written. The original is copied to `data.v1.vault` before the first upgrade.
- A counter-based code is only shown after its new counter is saved.

## Read it in this order

| File | What it does |
| --- | --- |
| `ApexAuthApp.cs` | Name, words and the tick in the mark |
| `AccountVault.cs`, `AccountItems.cs` | Accounts in an `Apex.Vault` |
| `AccountForm.cs` | Checks what someone typed for an account |
| `SetupScan.cs` | From QR codes and copied links to accounts, also when a transfer has several codes |
| `AccountSearch.cs` | Which accounts match a search |
| `Legacy/` | The first version's format: scrypt, AES-128-CBC and HMAC-SHA256 |

## What it builds on

| Module or package | For |
| --- | --- |
| Apex.App | The app's identity |
| Apex.Design | The base of the mark |
| Apex.Otp | Accounts and codes |
| Apex.Vault | The encrypted file |

## What it may touch

| What | For |
| --- | --- |
| Cryptography | Opening version 1 files |

## Check it

```powershell
dotnet test tests/ApexAuth.Core.Tests
```
