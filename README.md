<div align="center">

<img src="docs/images/logo.svg" width="96" alt="">

# ApexAuth

**Your 2-step codes, one click away in the Windows tray.**<br>Encrypted, fully offline and nice to look at.

![Windows 11](https://img.shields.io/badge/Windows-11-6D61EB?style=flat-square) ![.NET 10](https://img.shields.io/badge/.NET-10-6D61EB?style=flat-square) ![WinUI 3](https://img.shields.io/badge/WinUI-3-6D61EB?style=flat-square) ![Works offline](https://img.shields.io/badge/works-offline-6D61EB?style=flat-square)

<br>

<img src="docs/images/codes-dark.png" width="32%" alt="Account list with codes in the dark theme">
<img src="docs/images/settings-dark.png" width="32%" alt="Settings with theme, accent colour and security options">
<img src="docs/images/codes-light.png" width="32%" alt="Account list with codes in the light theme with a teal accent">

</div>

## Features

- **Add accounts your way.** Scan a QR code on your screen, use an image or link, or type the setup key.
- **Switch easily.** Move accounts to and from Google Authenticator with its transfer QR codes.
- **Get in fast.** Unlock with Windows Hello or your master password.
- **Find it, click it, paste it.** Type to search, click to copy, drag to reorder.
- **Make it yours.** Light or dark, with any accent colour.
- **Stays out of the way.** Locked in the tray, it gives memory it no longer needs back to Windows.
- **Stay safe.** Save encrypted backups and restore them any time.
- **Forgot your password?** 12 words on paper open your vault again.

## Security

- **Strong encryption.** XChaCha20-Poly1305, with a key made from your password by Argon2id.
- **Never online.** There is no network code in the app.
- **Locks itself.** When you're away, and when Windows locks, sleeps or signs you out.
- **Keeps codes private.** Hidden from screenshots and screen sharing. Copied codes are cleared after 30 seconds.

> [!IMPORTANT]
> If you forget your master password, only a recovery phrase can open your vault. Make one in Settings and write it down. It opens your vault and backup files, but can't bring your accounts back without one of them.
>
> Closing the window hides ApexAuth in the tray but doesn't lock it.

## Get started

You need Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/SaiMurali2006/ApexAuthenticator.git
cd ApexAuthenticator
dotnet run --project src/ApexAuth -c Release
```

To make a copy that runs on PCs without .NET:

```powershell
dotnet publish src/ApexAuth -c Release --self-contained -o publish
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

- [How the code is split](docs/architecture.md), and where to look for what
- [The vault file, byte by byte](docs/vault-format.md)

Each module has a README that says what it builds on and what it may touch. A test compares that with the compiled code, and checks that nothing can use the network:

```powershell
dotnet test tests/Apex.Modules.Tests
```

Tests for one module: `dotnet test tests/Apex.Vault.Tests`

## Build on it

The same modules are meant for more Apex apps. None of these plans is built yet.

- [Make a new app](docs/new-app.md), starting from a tiny sample
- [Design language](docs/design.md)
- [Plan: sync between devices](docs/sync-plan.md)
- [Plan: a Mac version](docs/mac-plan.md)

Want to work on the code? Start with [CLAUDE.md](CLAUDE.md).
