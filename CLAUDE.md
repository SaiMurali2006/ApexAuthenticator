# ApexAuth and ApexPass — CLAUDE.md

> **Read next.** [docs/architecture.md](docs/architecture.md) shows how the modules fit together. Each module has a README with its job, its promises and what it may touch. [docs/design.md](docs/design.md) is the design language of the Apex family: add a line to its changelog when type, colour, shape or movement changes.
>
> **Open work.** [TODO.md](TODO.md) lists what to do next, most urgent first.

## What this is
Two Windows apps that live in the system tray: ApexAuth, an authenticator, and ApexPass, a password manager. Both are made of the same modules, which later Apex apps and a Mac version share too. C# + WinUI 3 (Windows App SDK, unpackaged). Fully offline: no code in this repo may open a network connection.

Targets .NET 10 (LTS); versions live in `Directory.Build.props`.

## Build, test, run
```powershell
dotnet build src/ApexAuth                 # or src/ApexPass
dotnet test ApexAuth.sln                  # everything
dotnet test tests/Apex.Vault.Tests        # one module
dotnet test tests/Apex.Modules.Tests      # borders, no network, READMEs match the code
dotnet run --project src/ApexAuth         # or src/ApexPass
```
Debug builds only: `APEXAUTH_DATA_DIR` redirects all data files, `APEXAUTH_ALLOW_CAPTURE=1` permits screenshots. ApexPass has `APEXPASS_DATA_DIR` and `APEXPASS_ALLOW_CAPTURE`. **Always set the data folder when testing**, so the real vaults in `%APPDATA%\ApexAuth` and `%APPDATA%\ApexPass` are never touched.

`src/Apex.WindowsApp.props` keeps parts of WinUI that no app uses out of the app folder. A missing part shows only when an app runs, never in a test, so start both apps after changing it.

## Layout
```
src/                      Shared by every system (net10.0, no Windows):
  Apex.Vault/              Encrypted file, recovery phrase, password strength
  Apex.Otp/                Codes, setup links, Google transfers
  Apex.Qr/                 QR codes
  Apex.Design/             Colours, contrast, movement, app marks
  Apex.App/                AppSession: locking, unlocking, saving, identity checks; settings, sentences
  ApexAuth.Core/           Accounts, adding, searching, read-only v1 files
  ApexPass.Core/           Entries, forms, search, password generator, check-up, imports
                          Windows only:
  Apex.Platform.Windows/   Every Win32/WinRT call: tray, window, clipboard, Hello, session, capture, pickers
  Apex.UI.Windows/         Tokens.xaml, Styles.xaml, ThemeService, Springs, shared controls such as ItemList and ItemCard
  Apex.Shell.Windows/      AppShell (window, navigation, dialogs), lock screen, Settings, phrase and password dialogs
  ApexAuth/                AppHost, list of codes, account dialogs
  ApexPass/                AppHost, list of entries, dialogs for entries, generator, check-up and import
samples/ApexSample/       Tiny app on the same modules; style guide and start for a new app
tests/                    One project per shared module, and Apex.Modules.Tests for the borders
docs/                     Architecture, vault format, design; plans for sync, a Mac version and new apps
```

## Conventions
- File-scoped namespaces, `sealed` classes, no DI container, no MVVM framework. XAML for static layout, code-behind for behaviour.
- Comments only for a non-obvious constraint. No dead code, no speculative options.
- Whatever decides something goes into a shared module, with a test. Code in a Windows module only shows, asks and passes on, so a Mac version never needs a second copy of a rule.
- One module, one namespace. A shared `Apex.*` module never knows an app. When a module uses or touches something new, update its README, or `Apex.Modules.Tests` fails.
- KDF work never runs on the UI thread.
- Colours are decided in `Apex.Design/ThemeColors.cs`, movements in `Apex.Design/Motion.cs`. `Tokens.xaml` copies the colours for XAML. Never hardcode a colour in a view.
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
- The app forces a memory clean-up only while it is locked and hidden (`Apex.App/MemoryCleanup.cs`), because moving data around in memory could leave copies of open secrets behind. Don't trim the working set: that can write memory to the page file.
- The window is excluded from screen capture in release builds. Copied codes skip clipboard history and are cleared after 30 s if still ours.

## Design
Feel: a small, calm, premium Windows 11 app that is playful on touch. Fluent materials with the Apex identity.
- 400×640 window, bottom-right by the tray, plain window colour (pure white, near black, or black for OLED; no Mica), content into the title bar, rounded system corners.
- User accent (default violet `#7C73FF`), System/Light/Dark/OLED. Accent is for interactive elements, codes and rings only; surfaces stay neutral.
- `Segoe UI Variable`. Headings Bold/SemiBold, body Normal/SemiBold; codes in `Cascadia Mono, Consolas` SemiBold 28.
- Radii 8 / 12 / 16. Spacing on a 4 px grid; 16 px page margin. One primary button per view.
- Motion: springs, never linear. Press squish then bouncy release; lists stagger in; codes roll to the next one; nothing over ~500 ms. Honour the Windows "animation effects" setting.
- Everything reachable by keyboard, with `AutomationProperties.Name` on every icon-only control. Text contrast at least 4.5:1 in both themes with any accent.
- Copy is short and plain: sentence case, no jargon, no exclamation marks, errors say what to do next.

### Resource keys
Brushes (use `{ThemeResource}`): `ApexAccentBrush` `ApexOnAccentBrush` `ApexAccentSoftBrush` `ApexAccentTextBrush` (accent adjusted for contrast on surfaces) `ApexCardBrush` `ApexCardHoverBrush` `ApexCardStrokeBrush` `ApexTextBrush` `ApexMutedTextBrush` `ApexDangerBrush` `ApexSuccessBrush`

Styles (use `{StaticResource}`): buttons `ApexPrimaryButton` `ApexButton` `ApexIconButton` `ApexDangerButton` `ApexLinkButton` (for a HyperlinkButton); text `ApexTitleText` `ApexHeadingText` `ApexBodyText` `ApexCaptionText` `ApexErrorText` `ApexCodeText` `ApexSecretText`; inputs `ApexTextBox` `ApexPasswordBox`; `ApexCard` (Border); `ApexSegment` in an `ApexSegmentFrame` (joined choices); `ApexIcon` `ApexBadgeIcon` (FontIcon); `ApexLetterTile` `ApexLetterText`; `ApexDialog` (ContentDialog)
