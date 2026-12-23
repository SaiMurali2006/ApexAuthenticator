# ApexAuth

A small, encrypted authenticator for Windows. It lives in the system tray, shows your 2-step verification codes, and never goes online.

Built with C#, WinUI 3 and .NET 10 for Windows 11. It should also run on Windows 10 version 2004 or later, but that is untested.

## What it does

- **Codes:** time-based and counter-based, 6 to 8 digits, SHA-1, SHA-256 or SHA-512. Click a card to copy its code.
- **Adding accounts:** scan a QR code on your screen, open or paste an image, paste an `otpauth://` link, or type the setup key.
- **Google Authenticator:** reads its transfer QR codes, and makes them to move accounts to a phone.
- **Finding accounts:** start typing to search. Drag cards, or press Alt+Up and Alt+Down, to reorder them.
- **Unlocking:** a master password, and Windows Hello if you turn it on.
- **Backups:** encrypted files that open with the master password you had when you made them.
- **Looks:** light, dark or system theme, with any accent colour. Animations follow the Windows setting.

## Security

- **Encryption:** the vault is encrypted with XChaCha20-Poly1305. The key comes from your master password through Argon2id with 256 MiB of memory.
- **Offline:** ApexAuth contains no code that opens a network connection.
- **Locking:** ApexAuth locks when you've been idle for 5 minutes (you can change this), and when Windows locks, sleeps or signs you out. Locking wipes the keys and secrets from memory.
- **Closing the window** hides it to the tray and doesn't lock it. Use the lock button or the tray menu to lock straight away.
- **Clipboard:** copied codes stay out of clipboard history and cloud sync, and are cleared after 30 seconds.
- **Screen capture:** the window can't be seen in screenshots, recordings or screen sharing.
- **Secrets:** showing a QR code, exporting and moving accounts all ask for your password or Windows Hello first.

There is no way to recover a forgotten master password. ApexAuth can't protect you from malware that is already running under your Windows account.

## Upgrading from version 1

Your vault is upgraded the first time you unlock it, and old backups can still be imported. The original vault is kept as `data.v1.vault`. It still opens with your old password and uses weaker encryption, so once everything looks right, delete it in **Settings > Security**.

## Files

Everything is in `%APPDATA%\ApexAuth`:

| File | Contents |
| --- | --- |
| `data.vault` | Your accounts, encrypted |
| `settings.json` | Theme, accent colour and auto-lock time |
| `data.v1.vault` | Your vault from before the upgrade, if there was one |
| `data.damaged.vault` | A vault that could not be opened, if you chose to start again |

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet run --project src/ApexAuth
dotnet test tests/ApexAuth.Core.Tests
```

To make a folder that runs on a PC without .NET installed:

```powershell
dotnet publish src/ApexAuth -c Release --self-contained -o publish
```

`src/ApexAuth.Core` holds the vault, codes and QR handling, with no UI. `src/ApexAuth` is the app. [CLAUDE.md](CLAUDE.md) describes the layout, conventions and security model in detail.
