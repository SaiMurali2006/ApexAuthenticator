# ApexPass

The Windows app: the list of logins, cards and notes, and the dialogs around it. The rest comes from the modules.

**On a Mac** these screens are written again. What they decide is already in [ApexPass.Core](../ApexPass.Core/README.md).

## Read it in this order

| File | What it does |
| --- | --- |
| `AppHost.cs` | Plugs the views below into the shell |
| `Views/HomeView.xaml.cs` | The list, search and filters |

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

## What it may touch

| What | For |
| --- | --- |
| Direct calls into Windows | One call that Microsoft's SDK adds to every app, to load WinUI |
| Environment variables | Two that the same SDK code sets for its own process |

## Check it

```powershell
$env:APEXPASS_DATA_DIR = "$env:TEMP\apexpass-test"
dotnet run --project src/ApexPass
```

Always set `APEXPASS_DATA_DIR`, so a test never touches your real vault.
