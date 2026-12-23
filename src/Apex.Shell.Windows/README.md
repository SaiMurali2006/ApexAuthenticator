# Apex.Shell.Windows

A complete, empty Apex app for Windows. The namespace is `Apex.Shell`. It brings the window by the tray, the lock screen, Settings, backups, the recovery phrase and Windows Hello. An app adds what its vault holds and one view.

It only shows and asks. What happens when the app locks, unlocks or saves is decided in [Apex.App](../Apex.App/README.md).

**On a Mac** this module is written again, as `Apex.Shell.Mac`, on the same `AppSession`.

## What it promises

- The app locks when nobody uses it, and when Windows locks, signs out or sleeps.
- Hiding the window closes an open dialog, because it may show a secret.
- Hidden and locked, the app gives back the memory of closed screens. `Apex.App` decides when.
- An unexpected error locks the app instead of leaving it open.

## Read it in this order

| File | What it does |
| --- | --- |
| `AppShell.cs` | An `AppSession` with a window, tray icon, theme and dialogs |
| `AutoLock.cs`, `HelloDevice.cs` | Mouse and keyboard for `IdleDeadline`; Windows Hello as an `IQuickUnlockDevice` |
| `Views/LockView.xaml.cs` | Create a vault, unlock, start again after damage |
| `Views/SettingsView.xaml.cs` | Appearance, security, backup |
| `Views/PhraseFlow.cs` and the dialogs | Making and using the 12 words, changing the password |
| `IHomeView.cs`, `SettingsCard.cs` | What an app plugs in |

## Use it

```csharp
public sealed class NotesHost() : AppShell<Note>(Identity, mark, vault)
{
    protected override IHomeView CreateHome() => new NotesView(this);
}
```

The steps from an empty folder to a running app: [docs/new-app.md](../../docs/new-app.md).

Inside a view:

| Call | For |
| --- | --- |
| `Run(async () => …)` | The start of every click that does something slow. Shows errors as a message. |
| `TrySaveAsync(vault => …)` | Changing the vault |
| `AttemptAsync(vault => …)` | Checking a password; returns the message to show |
| `ConfirmIdentityAsync(…)` | Asking for Hello or the password before showing a secret |
| `ConfirmAsync`, `ShowDialogAsync`, `Toast` | Questions and messages. Dialogs close when the app locks. |
| `Clipboard.Copy(…)` | Copying a secret |

## What it builds on

| Module or package | For |
| --- | --- |
| Apex.App | Everything that decides |
| Apex.Design | The accent colours in Settings, and the app's mark |
| Apex.Platform.Windows | Tray, Hello, clipboard, window |
| Apex.UI.Windows | Styles, animations, messages |
| Apex.Vault | Recovery phrases, and the state of the vault |
| WinUI | Screens |

## What it may touch

Nothing.

It reaches files, the clipboard and Windows Hello only through the modules above.

## Check it

`dotnet run --project samples/ApexSample` runs the shell with a tiny app in it.
