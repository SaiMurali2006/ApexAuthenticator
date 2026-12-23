# Plan: a Mac version

**The Mac app is not built yet.** Everything that can be shared is ready for it. Four modules have to be written differently, because they are about what the user sees and about the system itself.

| Shared, the same file on both | Written differently for each system |
| --- | --- |
| `Apex.Vault`: the encrypted file. The same `data.vault` opens on both. | `Apex.Platform.Windows` → `Apex.Platform.Mac` |
| `Apex.Otp`: codes, links, transfers | `Apex.UI.Windows` → `Apex.UI.Mac` |
| `Apex.Qr`: QR codes | `Apex.Shell.Windows` → `Apex.Shell.Mac` |
| `Apex.Design`: colours, contrast, movement, the mark | `ApexAuth` → `ApexAuth.Mac` |
| `Apex.App`: locking, unlocking, asking who is there, settings, sentences | |
| `ApexAuth.Core`: accounts, adding, searching, files from the first version | |

No code asks "Windows or Mac?". Each app is put together from the shared modules and the four for its system.

## How we know the shared part is ready

- The shared modules are compiled once, for any system. The compiler refuses a call that only works on Windows.
- `tests/Apex.Modules.Tests` checks that they use nothing from Windows, that no sentence in them mentions Windows, and that the encryption library is there for Apple silicon and Intel Macs.
- On 2026-12-23 they were built for both kinds of Mac, on a Windows PC. They have **not been run on a Mac** yet. That is step 1 below.

## What each Mac module has to do

### `Apex.Platform.Mac`

| `Apex.Platform.Windows` | On a Mac | Watch out |
| --- | --- | --- |
| `TrayIcon` | `NSStatusItem` in the menu bar | The window opens below the icon, at the top right |
| `WindowsHello` | A random 32-byte secret in the Keychain that only opens with Touch ID | See below |
| `SecureClipboard` | `NSPasteboard`, marked as concealed and for this Mac only | Without "this Mac only", Universal Clipboard sends codes to other devices |
| `ScreenGrabber` | ScreenCaptureKit | macOS asks the user for permission first |
| `NativeWindow`, blocking screen capture | `NSWindow.sharingType = none` | Newer macOS versions may ignore it. Test it before promising it. |
| `SessionWatcher` | Notifications for screen lock, sleep and switching users | |
| `SystemClock` | `mach_continuous_time` | It has to count through sleep, or the app won't lock after it |
| `SingleInstance` | macOS does this for app bundles | |
| `FileDialogs` | `NSOpenPanel`, `NSSavePanel` | |
| `ProcessHardening` | Hardened Runtime, when the app is signed | |

**Touch ID.** Windows Hello gives the same signature every time, and the vault makes a key from it. Signatures from a Mac's Secure Enclave are different every time, so they can't be used that way. Instead the Keychain keeps random bytes behind Touch ID, and the Mac's `IQuickUnlockDevice` hands those out. The vault format doesn't change.

Quick unlock belongs to one device. A vault copied from a PC to a Mac opens with the password or the recovery phrase, and Touch ID is turned on there anew.

### `Apex.UI.Mac`

- A theme file with the colours of `ThemeColors`, and a test like `ThemeCopyTests` that compares the two.
- The movements of `Motion`. `Spring.Left` gives the position at any time, for a toolkit without springs of its own.
- The styles in [design.md](design.md), shown on a page like the one in `samples/ApexSample`.

### `Apex.Shell.Mac`

A class based on `AppSession`. It supplies what the shared rules ask for, and the compiler lists anything that is missing:

| Member | On a Mac |
| --- | --- |
| `Device` | Touch ID as an `IQuickUnlockDevice` |
| `ShowLock`, `ShowHome` | Swap the view, and drop the old one |
| `AskPasswordAsync`, `CloseDialog` | The password dialog |
| `ShowToast`, `IsWindowVisible` | Messages |
| `ClearClipboardIfOurs` | The clipboard above |

It also calls `LockVault` when the Mac locks or sleeps and `FreeMemorySoon` when it hides the window, and feeds mouse and keyboard to `IdleDeadline`. Then come the screens: lock screen, Settings, and the dialogs for the password and the 12 words.

### `ApexAuth.Mac`

The list of codes, the card, and the dialogs. What they decide is in `ApexAuth.Core`: `AccountForm`, `SetupScan`, `AccountSearch`.

## Which tool for the screens

| Choice | For | Against |
| --- | --- | --- |
| **Avalonia** (recommended) | C#, so it uses all shared modules directly. Full control over the look and the springs. | One more package to trust. Doesn't look like a Mac app by itself. |
| SwiftUI | The most natural on a Mac | A second language, and a bridge to the C# modules that handles secrets |
| .NET MAUI | C# | Made for phones first. A small menu bar app needs a lot of extra work. |

Windows keeps WinUI. Moving both to one toolkit would mean rebuilding the Windows screens for no gain there.

## Order of work, on a real Mac

1. Run the tests of the shared modules:

   ```sh
   for m in Apex.Vault Apex.Otp Apex.Qr Apex.Design Apex.App ApexAuth.Core; do dotnet test tests/$m.Tests; done
   ```

2. `Apex.Platform.Mac`, one part at a time, each tried by hand.
3. `Apex.UI.Mac` and its style page.
4. `Apex.Shell.Mac`, tried with a copy of the sample app.
5. `ApexAuth.Mac`.
6. Signing and notarising, so that macOS lets people open the app. This needs a paid Apple developer account.
