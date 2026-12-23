# To do

Work from top to bottom. Read [CLAUDE.md](CLAUDE.md) first. Remove an item when it is done and checked in the running app.

## 1. Fix mouse clicks (bug, do this first)

**Reported by the owner:** most elements can't be clicked with the mouse. They only react to the Enter key.

**Why it was missed:** every UI test so far pressed buttons through UI Automation, which skips mouse input. No real mouse click was ever tested.

**Cause: not found yet.** What is known:

- Ruled out: the title bar drag area. It covers only the top 40 px (at 125% scaling), and Windows sends clicks below it to the app content.
- Main suspect, not proven: the press animation. All three button styles in `Themes/Styles.xaml` set `motion:Bounce.Press`, and `AccountCard` and `DialogChrome` call `Springs.AttachPress`. It scales the button while the mouse is down, which may make the button lose the pointer before the click counts.
- Also check: the entrance animations in `Springs.Enter`, and `CardReorder`, which listens to the pointer on the whole card list.
- Posting `WM_LBUTTONDOWN` to the window doesn't work as a test. WinUI ignores it, even for controls that are fine.

**Start here:**

1. Click every kind of control with a real mouse and note which ones fail: icon buttons, normal buttons, cards, the card menu, dialog buttons, theme choices, colour swatches, the drop-down, the switch.
2. Turn off "Animation effects" in Windows and try again. If clicks work, an animation is the cause.
3. Remove the `Bounce.Press` setters. If that fixes it, animate something inside the button instead of the button itself.

**Done when:** every control works with a real mouse, by touch and by keyboard, dragging a card still reorders it, and the press animation still feels bouncy.

## 2. Recovery phrase

**Goal:** a 12-word phrase, like crypto wallets have, that opens the vault when the master password is forgotten.

**What it can't do:** a wallet phrase recreates the whole wallet. This one can't, because each website picks its own setup key. The phrase only opens an existing vault or backup file. Say this plainly in the app.

**How it should work**

- Offered when creating a vault, and in Settings > Security for existing ones. Optional.
- Making or replacing a phrase asks for the master password or Windows Hello first.
- The words are shown once. The user then types a few of them back to prove they wrote them down.
- "Forgot password?" on the lock screen asks for the 12 words, then for a new master password.
- Backups should open with the phrase too. Otherwise a forgotten password still makes them useless.

**Security**

- Use the BIP-39 English word list and checksum: 128 random bits make 12 words. Embed the list, check its hash in a test, and check its licence. Test against the official vectors.
- Add a third key slot, `recovery`, next to `password` and `hello`. 128 random bits don't need Argon2id; HKDF-SHA256 is enough.
- Never store the phrase, log it or put it on the clipboard. Clear it from memory after use. Use the same back-off as for wrong passwords.
- Raise the vault format to version 3. The current build refuses unknown fields and would call the file damaged instead of asking for an update. Version 2 vaults and backups must still open.

**Decide first:** `VaultService.ChangePassword` and `ExportBackup` create a new data key, and the app won't have the phrase at that point. A simple slot would be lost on every password change and missing from every backup. Two ways out:

- **Recommended:** derive an X25519 key pair from the phrase and keep only the public key, so the app can wrap new data keys without the phrase. Keep a copy of the public key inside the encrypted payload and compare the two, so nobody can swap in their own key by editing the file.
- **Simpler:** drop the phrase on a password change and ask the user to make a new one. Backups then can't be opened with it.

**Done when:** tests cover create, recover, wrong word, wrong checksum, replace, remove, password change, backups and tampering, version 2 files still open, and it works in the running app. Update the security model in CLAUDE.md and the "can't be recovered" warning in the README.

## 3. Check by hand

None of this has been tested on a real device:

- [ ] Windows Hello: turn on, lock, unlock, cancel, turn off
- [ ] Scan a "Move to phone" code with Google Authenticator
- [ ] Tray icon: left click, right click, menu
- [ ] Windows lock, sleep and sign-out all lock the vault
- [ ] A copied code pastes correctly and is gone after 30 seconds
- [ ] 150% text size, high contrast, two monitors with different scaling
- [ ] Windows 10
- [ ] Memory over a long day. It grew from 160 to 194 MB over 22 quick locks and was levelling off.

## 4. Ideas

Ask the owner before starting any of these.

- **Start with Windows:** a switch in Settings, off by default. The app has no autostart yet.
- **Download:** a GitHub release with a ready-to-run build, so people don't need the .NET SDK.
- **Automatic checks:** a GitHub Actions workflow that builds and runs the tests on every push.
- **Edit a setup key:** today you have to delete the account and add it again.
- **Matching logo:** the `.exe` icon has a dark A, the app and README have a white one.
- **Licence:** the repo is public but has none.
- **More hardening:** replace the data key when Windows Hello is turned off, warn when an older copy of the vault was put back, and clear a pasted setup link from the clipboard.

## Known limits

- A version 1 vault can't be opened from a read-only folder or a full disk, because the upgrade is saved first.
- Starting the app in the moment it is closing does nothing.
- One early build sometimes failed to start. It never happened again in 60 starts of the final build. The error message now shows a code.
