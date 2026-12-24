# How the code is split

ApexAuth, the authenticator, and ApexPass, the password manager, are made of the same modules. Each module does a single job, has its own tests, and can be read and checked without the others. They are also meant for later apps and for a Mac version. Every module has a README that says what it does, what it builds on and what it may touch.

```mermaid
flowchart TD
  subgraph win["Windows only, written again for a Mac"]
    Auth["ApexAuth<br>the list of codes"]
    Pass["ApexPass<br>the list of logins, cards and notes"]
    Shell["Apex.Shell.Windows<br>lock screen, Settings, tray, auto-lock"]
    UI["Apex.UI.Windows<br>styles, animations, controls"]
    Platform["Apex.Platform.Windows<br>every call into Windows"]
  end
  subgraph any["Shared by every system"]
    Core["ApexAuth.Core<br>accounts, adding, old files"]
    PassCore["ApexPass.Core<br>entries and their rules"]
    App["Apex.App<br>locking, unlocking, settings"]
    Vault["Apex.Vault<br>the encrypted file"]
    Otp["Apex.Otp<br>one-time codes"]
    Qr["Apex.Qr<br>QR codes"]
    Design["Apex.Design<br>colours, movement, app marks"]
  end
  Auth --> Shell & Core & Qr
  Pass --> Shell & PassCore
  Core --> App & Otp
  PassCore --> App
  Shell --> UI & Platform & App
  UI --> Design
  App --> Vault & Design
```

The arrows show the main connections, not every one.

## The modules

| Module | Its job | Packages | Test it alone |
| --- | --- | --- | --- |
| `Apex.Vault` | Encrypts, saves and opens the vault. Knows nothing about what is inside. | NSec (libsodium) | `dotnet test tests/Apex.Vault.Tests` |
| `Apex.Otp` | Makes codes; reads and writes setup links and Google Authenticator transfers | none | `dotnet test tests/Apex.Otp.Tests` |
| `Apex.Qr` | Pixels in, text out, and back | ZXing.Net | `dotnet test tests/Apex.Qr.Tests` |
| `Apex.Design` | The look and the movements as numbers, without any UI framework | none | `dotnet test tests/Apex.Design.Tests` |
| `Apex.App` | What every app does: lock, unlock, save, ask who is there. Locking always wins. | none | `dotnet test tests/Apex.App.Tests` |
| `ApexAuth.Core` | Accounts in the vault, adding and searching, and files from the first ApexAuth | none | `dotnet test tests/ApexAuth.Core.Tests` |
| `ApexPass.Core` | Entries in the vault, and every rule about them | none | `dotnet test tests/ApexPass.Core.Tests` |
| `Apex.Platform.Windows` | Tray, clipboard, Windows Hello, screen, session | WinUI | by hand |
| `Apex.UI.Windows` | Theme, styles, springs, shared controls | WinUI | `dotnet run --project samples/ApexSample` |
| `Apex.Shell.Windows` | A complete empty app: window, lock screen, Settings, recovery phrase, backups | WinUI | `dotnet run --project samples/ApexSample` |
| `ApexAuth` | The list of codes and adding accounts | WinUI | by hand |
| `ApexPass` | The list of logins, cards and notes, and the dialogs around it | WinUI | by hand |

`samples/ApexSample` is a tiny notes app made from the same modules. It proves they work without ApexAuth, shows every style on one page, and is the starting point for a new app: [new-app.md](new-app.md).

## Checked by a test

`dotnet test tests/Apex.Modules.Tests` looks at the compiled files to see what the code can do, not at the source. It fails when

- a module or a package it uses can reach the network, start another program, read the registry or load code while running,
- a module uses or touches something its README doesn't list, or the README lists too much,
- a shared module uses anything from Windows,
- anything but `Apex.Platform.Windows` calls Windows directly,
- a file ships with the app that nobody expected,
- the colours for Windows differ from the shared ones,
- a table in [design.md](design.md) differs from the code,
- a screen has a colour, font, text size, corner or movement of its own. The ones from before this check are listed in `SharedLookTests.cs`, and that list can only shrink.

It looks for known names in the code. It is a strong check against mistakes, but someone who wants to hide something can work around it. It also can't look inside libsodium or WinUI, which ships parts for the web that no module uses.

## Rules

1. **A shared module never knows an app.** Nothing named `Apex.*` refers to anything named `ApexAuth*` or `ApexPass*`. What only one app needs stays in its own two modules, such as `ApexPass` and `ApexPass.Core`.
2. **Shared modules stay free of Windows.** They target plain `net10.0`, use no WinUI, and call no system functions.
3. **Only `Apex.Platform.Windows` calls Windows directly.** It is the only project that allows unsafe code.
4. **No module opens a network connection.** Sync will be the first exception, in a module of its own: [sync-plan.md](sync-plan.md).
5. **A secret is a `byte[]` or a libsodium `Key`,** and its owner wipes it.
6. **Everything that touches the vault goes through `VaultRunner`.** That is what makes locking reliable.
7. **Colours and movements are decided in `Apex.Design`.** Theme files for each system copy the colours, and screens take everything from there. So one change reaches every app, and [design.md](design.md) says the same for other projects.
8. **Whatever decides something is shared.** Code for one system only shows, asks and passes on. That keeps Windows and Mac the same, and lets tests reach it.

## Where to look when you check the app

| Question | Read |
| --- | --- |
| Is the file safe if someone steals it? | [vault-format.md](vault-format.md), then `src/Apex.Vault/Format/VaultCrypto.cs` |
| What can the app see on my PC? | `src/Apex.Platform.Windows`, starting with `Native.cs` |
| Does it really lock? | `src/Apex.App/AppSession.cs` and `VaultRunner.cs`, and `tests/Apex.App.Tests/AppSessionTests.cs` |
| Can a bad QR code or link do harm? | `src/Apex.Otp` and `src/Apex.Qr` |
| What happens to a copied code? | `src/Apex.Platform.Windows/SecureClipboard.cs` |

## Where a new thing goes

| You want to add | Put it in |
| --- | --- |
| A new way to unlock | `Apex.Vault` (a new key slot), then the screen in the shell |
| A setting every app needs | `Apex.App`, then `SettingsView` in the shell |
| A card in Settings for one app | `SettingsCards` in that app's host |
| A colour | `ThemeColors`, then `Tokens.xaml` and a row in [design.md](design.md) |
| A movement | `Motion` in `Apex.Design`, and a row in [design.md](design.md) |
| A text size, a corner or another style | `Styles.xaml` in `Apex.UI.Windows`, and a row in [design.md](design.md) |
| A Windows setting for every app, such as screen scaling or how memory is handled | `src/Apex.WindowsApp.props` or `src/Apex.WindowsApp.manifest` |
| A rule, such as what a valid entry looks like | The shared module, with a test. Not a view. |
| A control two apps need | `Apex.UI.Windows`, and show it in the sample |
| A call into Windows | `Apex.Platform.Windows` |
| Another app | [new-app.md](new-app.md) |
| Another system | [mac-plan.md](mac-plan.md) |
