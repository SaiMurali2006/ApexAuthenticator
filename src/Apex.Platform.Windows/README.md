# Apex.Platform.Windows

Everything that talks to Windows itself. The namespace is `Apex.Platform`. No other module may call Windows functions directly, so this is the place to check what an app can see and do on a PC.

It knows nothing about vaults, accounts or screens.

**On a Mac** this module is written again, as `Apex.Platform.Mac`. [docs/mac-plan.md](../../docs/mac-plan.md) lists the Mac counterpart of each file.

## What it promises

- A copied secret is marked so that clipboard history, cloud clipboard and clipboard tools skip it, and is cleared after 30 seconds if it is still there.
- The window can't be captured or recorded in Release builds.
- The screen is only read when the app calls `ScreenGrabber`, and the copy in Windows memory is wiped straight after.
- `SessionWatcher` reports a lock, sign-out or sleep before Windows freezes the app.

## Read it in this order

| File | What it does |
| --- | --- |
| `Native.cs` | Every Windows function the family calls, in one list |
| `SecureClipboard.cs` | Copying a secret, and clearing it |
| `WindowsHello.cs` | Creating, using and removing the Hello key |
| `ScreenGrabber.cs`, `PixelImage.cs` | Pictures from the screen, a file or the clipboard |
| `SessionWatcher.cs` | Lock, sign-out, sleep |
| `ProcessHardening.cs` | Where DLLs may load from; no memory in crash reports |
| `NativeWindow.cs` | Size, place by the tray, block screen capture |
| `TrayIcon.cs`, `IconImage.cs`, `HiddenWindow.cs` | The tray icon and its menu |
| `SingleInstance.cs` | A second start shows the first one |
| `FileDialogs.cs`, `ErrorBox.cs`, `SystemClock.cs` | Small helpers |

## What it builds on

| Module or package | For |
| --- | --- |
| WinUI | Window handles, file dialogs, and Windows types |

## What it may touch

| What | For |
| --- | --- |
| Direct calls into Windows | Listed in `Native.cs` |
| Clipboard | Copying secrets, pasting pictures |
| Screen capture | Finding QR codes when the user asks |
| Windows Hello | Quick unlock |
| File dialogs | Choosing a picture or a backup |
| Files | Opening the picture the user chose |
| Other running programs | Telling the first instance to show itself, and bringing the Hello prompt to the front |
| Cryptography | A hash of the data folder, used as a name for the first instance |

## Check it

These parts need a real desktop, so they are checked by hand. `dotnet test tests/Apex.Modules.Tests` checks that the list above is complete.
