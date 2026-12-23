# ApexAuth — CLAUDE.md

> **Sibling spec.** [otherCLAUDE.md](otherCLAUDE.md) is the design-language spec for the Apex family of apps. When you change typography, colour, shape, or animation feel here, add a line to its changelog.
>
> **Open work.** [TODO.md](TODO.md) lists what to do next, most urgent first.

## What this is
A Windows authenticator that lives in the system tray. C# + WinUI 3 (Windows App SDK, unpackaged). Fully offline: no code in this repo may open a network connection.

Targets .NET 10 (LTS); versions live in `Directory.Build.props`.

## Build, test, run
```powershell
dotnet build src/ApexAuth
dotnet test tests/ApexAuth.Core.Tests
dotnet run --project src/ApexAuth
```
Debug builds only: `APEXAUTH_DATA_DIR` redirects all data files, `APEXAUTH_ALLOW_CAPTURE=1` permits screenshots. **Always set `APEXAUTH_DATA_DIR` when testing**, so the real vault in `%APPDATA%\ApexAuth` is never touched.

## Layout
```
src/ApexAuth.Core/   No UI, no Windows APIs. Models, Vault (v3 format), Legacy (read-only v1), Otp, Qr, Security (password strength, recovery phrase)
src/ApexAuth/        WinUI 3 app
  AppHost.cs         Owns every long-lived object; navigation, lock, tray, toast, dialogs
  Platform/          Win32/WinRT interop: tray, window, clipboard, Hello, session, capture, pickers
  Services/          Settings, theme, auto-lock
  Themes/            Tokens.xaml (colours, radii, type), Styles.xaml (control styles)
  Motion/            Composition spring animations
  Controls/          AccountCard, CountdownRing, ToastHost, StrengthMeter, QrImage, SpringExpander
  Views/             LockView, VaultView, SettingsView and dialogs
tests/               xUnit tests for Core, with vault fixtures written by the old WPF app
```

## Conventions
- File-scoped namespaces, `sealed` classes, no DI container, no MVVM framework. XAML for static layout, code-behind for behaviour.
- Comments only for a non-obvious constraint. No dead code, no speculative options.
- KDF work never runs on the UI thread.
- Colours come from `Themes/Tokens.xaml` or `ThemeService`; never hardcode a colour in a view.
- No new NuGet package without a strong reason. Lock files are committed.

## Security model
- **Vault v3** (`data.vault`, JSON envelope). A random 32-byte data key encrypts the payload with XChaCha20-Poly1305. Key slots wrap the data key:
  - `password`: Argon2id (256 MiB, 4 passes, 1 lane, 16-byte salt) → HKDF-SHA256 → wrapping key. Always present.
  - `hello` (optional): HKDF-SHA256 over a Windows Hello signature of a random stored challenge → wrapping key.
  - `recovery` (optional): 12 BIP-39 words (128 random bits) → HKDF-SHA256 → X25519 key pair. The data key is wrapped with HKDF-SHA256 over X25519(new ephemeral key, phrase's public key).
  - Associated data binds the purpose, format version and slot parameters to each ciphertext. The payload is padded to 1 KiB blocks so its size doesn't reveal the account count.
  - KDF parameters read from disk are bounds-checked before use (memory ≤ 1 GiB, passes ≤ 16; scrypt N ≤ 2^17, r = 8, p = 1, the most the old app wrote).
- **Recovery phrase.** Only its public key is stored, so password changes and backups can wrap their new data keys without the words. A copy of the public key sits inside the encrypted payload; if the two differ, the file counts as damaged, because someone may have planted their own key. The words are never stored, logged or put on the clipboard. Making or replacing a phrase asks for the master password or Windows Hello. Recovering sets a new password and data key and turns Hello off.
- Replacing or removing a phrase, or turning Hello off, keeps the data key, because a new one would need the password. Changing the master password replaces it.
- **v2** files (no recovery slot) still open and are written as v3 on their next save. Their password and hello slots carry over unchanged, so those two keep version 2 in their associated data.
- **Legacy v1** (scrypt + AES-128-CBC + HMAC-SHA256) is read-only. First unlock copies the original to `data.v1.vault`, then rewrites as v3.
- Writes are atomic: temp file, flush to disk, replace.
- Keys and account secrets are `byte[]`/`Key` and are zeroed on lock. Never put a secret in a `string` except where a UI text box forces it. Never log secrets, codes, passwords or URIs.
- New master passwords need at least 10 characters and a `Good` rating.
- Wrong passwords and recovery phrases back off from the 5th failure (1, 2, 4 … 60 s). This only slows typing at the PC: a restart resets it.
- Auto-lock on idle (default 5 min), Windows lock, sign-out and suspend. Hiding to the tray does not lock, but closes any open dialog, because it may show a secret.
- The window is excluded from screen capture in release builds. Copied codes skip clipboard history and are cleared after 30 s if still ours.

## Design
Feel: a small, calm, premium Windows 11 app that is playful on touch. Fluent materials with the Apex identity.
- 400×640 window, bottom-right by the tray, Mica Alt backdrop, content into the title bar, rounded system corners.
- User accent (default violet `#7C73FF`), Light/Dark/System. Accent is for interactive elements, codes and rings only; surfaces stay neutral.
- `Segoe UI Variable`. Headings Bold/SemiBold, body Normal/SemiBold; codes in `Cascadia Mono, Consolas` SemiBold 28.
- Radii 8 / 12 / 16. Spacing on a 4 px grid; 16 px page margin. One primary button per view.
- Motion: springs, never linear. Press squish then bouncy release; lists stagger in; codes pulse on change; nothing over ~500 ms. Honour the Windows "animation effects" setting.
- Everything reachable by keyboard, with `AutomationProperties.Name` on every icon-only control. Text contrast at least 4.5:1 in both themes with any accent.
- Copy is short and plain: sentence case, no jargon, no exclamation marks, errors say what to do next.

### Resource keys
Brushes (use `{ThemeResource}`): `ApexAccentBrush` `ApexOnAccentBrush` `ApexAccentSoftBrush` `ApexAccentTextBrush` (accent adjusted for contrast on surfaces) `ApexCardBrush` `ApexCardHoverBrush` `ApexCardStrokeBrush` `ApexTextBrush` `ApexMutedTextBrush` `ApexDangerBrush` `ApexSuccessBrush`

Styles (use `{StaticResource}`): buttons `ApexPrimaryButton` `ApexButton` `ApexIconButton` `ApexDangerButton` `ApexLinkButton` (for a HyperlinkButton); text `ApexTitleText` `ApexHeadingText` `ApexBodyText` `ApexCaptionText` `ApexCodeText`; inputs `ApexTextBox` `ApexPasswordBox`; `ApexCard` (Border); `ApexDialog` (ContentDialog)
