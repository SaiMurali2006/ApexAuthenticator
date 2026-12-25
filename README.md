<div align="center">

<img src="docs/images/logo.svg" width="80" alt="ApexAuth">&nbsp;&nbsp;<img src="docs/images/logo-pass.svg" width="80" alt="ApexPass">

# ApexAuth and ApexPass

**Your 2-step codes and your passwords, one click away in the Windows tray.**<br>Encrypted, fully offline and nice to look at.

![Windows 11](https://img.shields.io/badge/Windows-11-6D61EB?style=flat-square) ![.NET 10](https://img.shields.io/badge/.NET-10-6D61EB?style=flat-square) ![WinUI 3](https://img.shields.io/badge/WinUI-3-6D61EB?style=flat-square) ![Works offline](https://img.shields.io/badge/works-offline-6D61EB?style=flat-square)

</div>

Two apps with the same look and the same security. Each has its own vault and its own master password, so your codes and your passwords stay apart.

## ApexAuth

An authenticator for the 6-digit codes that many sites ask for after your password.

<div align="center">
<img src="docs/images/codes-dark.png" width="32%" alt="Account list with codes in the dark theme">
<img src="docs/images/settings-dark.png" width="32%" alt="Settings with theme, accent colour and security options">
<img src="docs/images/codes-light.png" width="32%" alt="Account list with codes in the light theme with a teal accent">
</div>

- **Add accounts your way.** Scan a QR code on your screen, use an image or link, or type the setup key.
- **Switch easily.** Move accounts to and from Google Authenticator with its transfer QR codes.
- **Find it, click it, paste it.** Type to search, click to copy, drag to reorder.

## ApexPass

A password manager for logins, cards and notes.

<div align="center">
<img src="docs/images/passwords-light.png" width="32%" alt="List of logins, cards and notes in the light theme">
<img src="docs/images/details-dark.png" width="32%" alt="Details of a login with a hidden password">
<img src="docs/images/generator-dark.png" width="32%" alt="Password generator">
</div>

- **Bring your passwords along.** Import from Chrome, Edge, Brave, Opera, Firefox or Bitwarden.
- **Make strong ones.** The generator gives you random characters, or words that are easy to type.
- **Find the bad ones.** The check-up lists weak, reused and old passwords without going online.
- **Keep order.** Folders, favourites and a search that finds things as you type.

It doesn't fill in passwords in the browser. You copy them, and they are cleared from the clipboard after 30 seconds.

## Both apps

- **Get in fast.** Unlock with Windows Hello or your master password.
- **Make it yours.** Light, dark or pure black for OLED screens, with any accent colour.
- **Stay safe.** Save encrypted backups and restore them any time.
- **Forgot your password?** 12 words on paper open your vault again.
- **Stay out of the way.** Locked in the tray, they give memory they no longer need back to Windows.

## Security

- **Strong encryption.** XChaCha20-Poly1305, with a key made from your password by Argon2id.
- **Never online.** There is no network code in the apps.
- **They lock themselves.** When you're away, and when Windows locks, sleeps or signs you out.
- **They keep secrets private.** Hidden from screenshots and screen sharing. Copied codes and passwords stay out of the clipboard history and are cleared after 30 seconds.

> [!IMPORTANT]
> If you forget your master password, only a recovery phrase can open your vault. Make one in Settings and write it down. It opens your vault and backup files, but can't bring anything back without one of them.
>
> Closing the window hides the app in the tray but doesn't lock it.

## Get started

You need Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/SaiMurali2006/ApexAuthenticator.git
cd ApexAuthenticator
dotnet run --project src/ApexAuth -c Release
dotnet run --project src/ApexPass -c Release
```

To make a copy that runs on PCs without .NET:

```powershell
dotnet publish src/ApexAuth -c Release --self-contained -o publish/ApexAuth
dotnet publish src/ApexPass -c Release --self-contained -o publish/ApexPass
```

## Check it yourself

The code is split into small modules, so you can check one without reading the rest.

| Module | Its job |
| --- | --- |
| `Apex.Vault` | The encrypted file |
| `Apex.Otp` | One-time codes |
| `Apex.Qr` | QR codes |
| `Apex.Design` | Colours, contrast and movement |
| `Apex.App` | Locking, unlocking and settings |
| `Apex.Platform.Windows` | Every direct call into Windows |
| `Apex.UI.Windows` | Styles and animations |
| `Apex.Shell.Windows` | Lock screen, Settings and tray |
| `ApexAuth.Core`, `ApexAuth` | The authenticator itself |
| `ApexPass.Core`, `ApexPass` | The password manager itself |

- [How the code is split](docs/architecture.md), and where to look for what
- [The vault files, byte by byte](docs/vault-format.md)

Each module has a README that says what it builds on and what it may touch. A test compares that with the compiled code, and checks that nothing can use the network:

```powershell
dotnet test tests/Apex.Modules.Tests
```

Tests for one module: `dotnet test tests/Apex.Vault.Tests`

## Build on it

Both apps are made of the same modules, and more Apex apps can be too. The two plans aren't built yet.

- [Make a new app](docs/new-app.md), starting from a tiny sample
- [Design language](docs/design.md)
- [Plan: sync between devices](docs/sync-plan.md)
- [Plan: a Mac version](docs/mac-plan.md)

Want to work on the code? Start with [CLAUDE.md](CLAUDE.md).
