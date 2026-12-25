# ApexAuth

The Windows app: the list of codes, adding accounts, and moving them to a phone. The rest comes from the modules.

**On a Mac** these screens are written again. What they decide is already in [ApexAuth.Core](../ApexAuth.Core/README.md).

## Read it in this order

| File | What it does |
| --- | --- |
| `AppHost.cs` | Plugs the views below into the shell |
| `Views/VaultView.xaml.cs` | The list of accounts: what is in it, when codes change, and what a card can do |
| `Controls/AccountCode.cs` | The code on a card, with its ring or "next code" button |
| `Views/AddFlow.cs` | Adding from the screen, a picture or the clipboard |
| `Views/AccountDialog.xaml.cs` | Adding and editing by hand |
| `Views/TransferDialog.xaml.cs`, `Views/QrDialog.xaml.cs`, `Controls/QrImage.cs` | Accounts as QR codes |

## What it builds on

| Module or package | For |
| --- | --- |
| Apex.App | Shared sentences, and the session behind the shell |
| Apex.Design | Movement, and kinds of messages |
| Apex.Otp | Codes, links and transfers |
| Apex.Platform.Windows | Screen, clipboard and file dialogs |
| Apex.Qr | Reading and drawing QR codes |
| Apex.Shell.Windows | The whole app around the list |
| Apex.UI.Windows | The list and its cards, styles and animations |
| Apex.Vault | Saving accounts |
| ApexAuth.Core | Identity, the account vault, and the rules for adding |
| WinUI | Screens |

## What it may touch

| What | For |
| --- | --- |
| Clipboard | Reading a setup link the user copied |
| Direct calls into Windows | One call that Microsoft's SDK adds to every app, to load WinUI |
| Environment variables | Two that the same SDK code sets for its own process |

## Check it

```powershell
$env:APEXAUTH_DATA_DIR = "$env:TEMP\apexauth-test"
dotnet run --project src/ApexAuth
```

Always set `APEXAUTH_DATA_DIR`, so a test never touches your real vault.
