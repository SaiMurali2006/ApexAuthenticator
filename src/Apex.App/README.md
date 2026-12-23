# Apex.App

What every app of the family does, on any system and without any screens: lock, unlock, save, ask who is there, and say how it went. A Windows or Mac shell adds only what the user sees.

## What it promises

- **Locking wins.** It takes effect at once, or the moment the running work ends. Work that was running then fails, so no screen carries on with a locked vault.
- An answer the user gave before a lock no longer counts after it.
- The vault is wiped before anything else happens, because the system may end the app at any moment.
- Vault work runs one job at a time and never on the thread that draws the window.
- After five wrong guesses the next one has to wait: 1, 2, 4 … 60 seconds.
- Only our own sentences are shown to the user. An unknown error becomes "Something went wrong", so a path or a secret inside it can't end up on the screen.
- `settings.json` never holds a secret.
- Two seconds after the window is hidden, the memory of closed screens goes back to the system, but only while the vault is locked. Cleaning up moves data around in memory and could leave copies of open secrets behind.

## Read it in this order

| File | What it does |
| --- | --- |
| `AppSession.cs` | The rules above, and what a shell has to supply (the `abstract` members) |
| `VaultRunner.cs` | The only door to the vault |
| `IQuickUnlockDevice.cs` | What Windows Hello or Touch ID has to be able to do |
| `IdleDeadline.cs` | When an app nobody uses locks |
| `MemoryCleanup.cs` | Gives memory back while the app waits, locked and out of sight |
| `NewPassword.cs`, `PhraseCheck.cs` | Rules for a new password, and for typing back a few of the 12 words |
| `UserText.cs` | Shared sentences |
| `AppIdentity.cs`, `AppSettings.cs` | Name, data folder and words of an app; theme, accent and lock time |

## Use it

```csharp
public abstract class MacShell(AppIdentity app, IVault vault) : AppSession(app, vault)
{
    public override void ShowLock() => …
    protected override void ClearClipboardIfOurs() => …
}
```

[Apex.Shell.Windows](../Apex.Shell.Windows/README.md) is a complete example. `tests/Apex.App.Tests/AppSessionTests.cs` has the smallest one.

In Debug builds, `APEXNOTES_DATA_DIR` moves all files of an app called ApexNotes to another folder, and `APEXNOTES_ALLOW_CAPTURE=1` permits screenshots. Release builds ignore both.

## What it builds on

| Module or package | For |
| --- | --- |
| Apex.Design | The accent colour in the settings, and kinds of messages |
| Apex.Vault | The vault it guards |

## What it may touch

| What | For |
| --- | --- |
| Files | `settings.json`, and `theme.json` from the first ApexAuth |
| Environment variables | The two test switches, in Debug builds only |

## Check it

```powershell
dotnet test tests/Apex.App.Tests
```
