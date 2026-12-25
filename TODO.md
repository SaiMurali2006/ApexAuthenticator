# To do

Work from top to bottom. Read [CLAUDE.md](CLAUDE.md) first. Remove an item when it is done and checked in the running app.

## Next: finish ApexPass

- [ ] **Merge the import fixes.** They are done and tested on the branch `worktree-agent-abccd20049c8cde0d`. One conflict, in `src/ApexPass.Core/README.md`: keep the rows of both sides. Read the diff first. "Ask for the master password again" alone shouldn't make the app say that the file has to be kept (`ImportText.After`).
- [ ] **Finish the review of the list and the dialogs.** It was stopped before it reported anything.
- [ ] Look at the new marks in both apps, in the title bar, on the lock screen and in the tray, in light and dark.
- [ ] Run every test and a Release build, then try both apps by hand.
- [ ] README: it only covers ApexAuth, and its pictures show the old look.

## Next: the new look

The owner has seen before and after pictures and said yes. Do it in the shared modules, so that both apps get it: `ThemeColors.cs`, `AvatarColors.cs`, `Tokens.xaml`, and the tables, tiles and changelog in `docs/design.md`.

- [ ] **Light:** `Window` `#F5F5F8`, `Card` `#FFFFFF`, `CardHover` `#F9F9FC`, `CardStroke` `#1A1A2E14`, `Overlay` and `Toast` `#FFFFFF`, `Track` `#1A1A2E17`, `Text` `#17171D`, `MutedText` `#63636F`, `Danger` `#DC1041`, `DangerFill` `#E31F46` (hover and pressed a little darker), `Warning` `#A95B00`, `Success` `#007F4E`. Letter tiles: L 0.935 and C 0.042, their letters L 0.5 and C 0.15.
- [ ] **Dark:** `Window` `#17171B`, `CardStroke` `#FFFFFF12`, `Overlay` `#232328`, `Toast` `#2E2E35`. The rest stays.
- [ ] **Window material:** `MicaKind.Base` instead of `BaseAlt` in `ThemeService.cs`, which is brighter in light. A faint shadow under the cards in light, as in the pictures.

## 1. Check by hand

None of this has been tested on a real device:

- [ ] Mouse clicks everywhere, once more after the split into modules
- [ ] Windows Hello: turn on, lock, unlock, cancel, confirm a new recovery phrase, turn off
- [ ] Scan a "Move to phone" code with Google Authenticator
- [ ] Tray icon: left click, right click, menu
- [ ] Windows lock, sleep and sign-out all lock the vault
- [ ] A copied code, and a copied password, pastes correctly and is gone after 30 seconds
- [ ] ApexPass: import a real file from your browser, and one from Bitwarden
- [ ] Drag cards in ApexAuth with the mouse and with a finger, now that the list is shared
- [ ] 150% text size, high contrast, two monitors with different scaling
- [ ] Touch screen: tap buttons and dialogs, scroll the list with a finger
- [ ] Windows 10
- [ ] Memory over a long day of real use. In a test with 50 quick locks, Task Manager stayed between 92 and 103 MB. An empty WinUI window alone needs 63 MB.

## 2. Ideas

Ask the owner before starting any of these.

- **Mac version:** [the plan](docs/mac-plan.md). Everything shared is ready. Four modules have to be written on a real Mac.
- **Sync between devices:** [the plan](docs/sync-plan.md), with questions for the owner.
- **ApexPass, next steps:** filling in passwords in the browser (needs an extension and a safe way to talk to it), a hint when an imported password is on a public list of leaked ones without going online, and attachments.
- **Start with Windows:** a switch in Settings, off by default. The app has no autostart yet.
- **Download:** a GitHub release with a ready-to-run build, so people don't need the .NET SDK.
- **Automatic checks:** a GitHub Actions workflow that builds and runs the tests on every push.
- **Much less memory in the tray:** close the window's process after a lock and keep a tiny one with the tray icon. Opening the app would then take as long as starting it, about half a second. Not tried yet.
- **Edit a setup key:** today you have to delete the account and add it again.
- **Licence:** the repo is public but has none.
- **More hardening:** replace the data key when Windows Hello is turned off or the recovery phrase is replaced or removed, warn when an older copy of the vault was put back, and clear a pasted setup link from the clipboard.

## Known limits

- A version 1 vault can't be opened from a read-only folder or a full disk, because the upgrade is saved first.
- Starting the app in the moment it is closing does nothing.
- One early build sometimes failed to start. It never happened again in 60 starts of the final build. The error message now shows a code.
