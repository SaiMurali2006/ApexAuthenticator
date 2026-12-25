# ApexPass

The Windows app: the list of logins, cards and notes, and the dialogs around it. The rest comes from the modules.

**On a Mac** these screens are written again. What they decide is already in [ApexPass.Core](../ApexPass.Core/README.md).

## Read it in this order

| File | What it does |
| --- | --- |
| `AppHost.cs` | Plugs the views below into the shell, adds cards to Settings, and copies secrets |
| `Views/HomeView.xaml.cs` | The list, search and filters |
| `Views/EntryDetailsDialog.xaml.cs` | One entry, to read and to copy |
| `Views/EntryDialog.xaml.cs` | Adds or edits a login, card or note |
| `Views/GeneratorPanel.xaml.cs` | Makes passwords, in the editor and in `GeneratorDialog` |
| `Views/HealthDialog.xaml.cs` | The check-up: weak, reused and old passwords |
| `Views/ImportFlow.cs` | Reads a file from a browser or Bitwarden, asks, and adds it |
| `Controls/` | The dots of a hidden secret, the eye and the copy button beside it, and boxes that copy past the clipboard history |

## What it builds on

| Module or package | For |
| --- | --- |
| Apex.App | Shared sentences, and the session behind the shell |
| Apex.Design | The app's mark, and kinds of messages |
| Apex.Platform.Windows | Clipboard and file dialogs |
| Apex.Shell.Windows | The whole app around the list |
| Apex.UI.Windows | Styles, animations and controls |
| Apex.Vault | Saving entries |
| ApexPass.Core | Identity, the vault of entries, and every rule |
| WinUI | Screens |

## What it promises

- A hidden secret is not on screen in any form, and a secret is never in an automation name, shown or hidden.
- Every copy, except of a title or a folder name, goes through `AppHost.TryCopy`, so it skips the clipboard history and is gone after 30 seconds.
- Dialogs empty their boxes when they close, and wipe the secrets that didn't go into the vault.

## What it may touch

| What | For |
| --- | --- |
| Files | Reads the file that the user picks to import. It never changes or deletes it. |
| Direct calls into Windows | One call that Microsoft's SDK adds to every app, to load WinUI |
| Environment variables | Two that the same SDK code sets for its own process |

## Check it

```powershell
$env:APEXPASS_DATA_DIR = "$env:TEMP\apexpass-test"
dotnet run --project src/ApexPass
```

Always set `APEXPASS_DATA_DIR`, so a test never touches your real vault.
