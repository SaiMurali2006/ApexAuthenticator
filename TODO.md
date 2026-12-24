# To do

Work from top to bottom. Read [CLAUDE.md](CLAUDE.md) first. Remove an item when it is done and checked in the running app.

## Next: a more modern look

The owner finds the look a bit outdated, most of all the light theme, where some colours don't go well together. Do this only in the shared modules, so that ApexAuth and ApexPass both get it.

- [ ] **Light theme first.** The window is a mid grey (`#DADADA`) with see-through white cards on it, which looks dull. Text needs a contrast of 4.5:1 on that grey, so the accent, red, amber and green all had to become dark and muddy. A lighter background with clearer cards lets them be fresher.
- [ ] **Colours that go together:** the accent, its soft background, the 12 letter tiles, and red, amber and green, checked side by side with every accent on offer.
- [ ] **Dark theme:** the same check. Change only what looks old.
- [ ] **Shapes and spacing:** cards, search field, buttons, dialogs, Settings and the lock screen. Keep the springs and the calm feeling.
- [ ] Show the owner before and after pictures of both apps in light and dark, and get a yes before it is final.
- [ ] Keep text at 4.5:1 or better, then update `docs/design.md` and its changelog.

## Next: new logos for ApexAuth and ApexPass

The owner wants a logo for each app that looks modern and secure. Today they are a plain bold "A" and "P" on a rounded square, and ApexPass still has ApexAuth's `.exe` icon. Do this together with the new look, so the colours fit.

- [ ] **Every logo has two parts.** One stands for "apex", the highest point, such as a peak or the tip of a triangle. It is exactly the same in both apps, and in every later app of the family. The other part says what the app is for: codes and proving who you are for "auth", such as a shield with a tick or a countdown ring, and passwords for "pass", such as a key or a keyhole.
- [ ] Draw three or four ideas for the pair and show them side by side at 16, 32 and 256 px, in light and dark. The owner picks one.
- [ ] Draw the apex part once, in `Apex.Design`, so that both apps take it from there and a change reaches both.
- [ ] Keep it simple enough to be recognised in the tray at 16 px. It must also work in every accent colour, because the tray icon follows the accent.
- [ ] Put the chosen ones everywhere: the shape in `ApexAuthApp.cs` and `ApexPassApp.cs`, both `Assets/AppIcon.ico`, `docs/images/logo.svg`, the pictures in the README, and "App marks" in `docs/design.md`.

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
