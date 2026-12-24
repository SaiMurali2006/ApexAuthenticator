# To do

Work from top to bottom. Read [CLAUDE.md](CLAUDE.md) first. Remove an item when it is done and checked in the running app.

## Next: a more modern look

The owner finds the look a bit outdated, most of all the light theme, where some colours don't go well together. Do this once the shared list and the dialogs of ApexPass are in, and only in the shared modules, so that ApexAuth and ApexPass both get it.

- [ ] **Light theme first.** The window is a mid grey (`#DADADA`) with see-through white cards on it, which looks dull. Text needs a contrast of 4.5:1 on that grey, so the accent, red, amber and green all had to become dark and muddy. A lighter background with clearer cards lets them be fresher.
- [ ] **Colours that go together:** the accent, its soft background, the 12 letter tiles, and red, amber and green, checked side by side with every accent on offer.
- [ ] **Dark theme:** the same check. Change only what looks old.
- [ ] **Shapes and spacing:** cards, search field, buttons, dialogs, Settings and the lock screen. Keep the springs and the calm feeling.
- [ ] Show the owner before and after pictures of both apps in light and dark, and get a yes before it is final.
- [ ] Keep text at 4.5:1 or better, then update `docs/design.md` and its changelog.

## 1. Check by hand

None of this has been tested on a real device:

- [ ] Mouse clicks everywhere, once more after the split into modules
- [ ] Windows Hello: turn on, lock, unlock, cancel, confirm a new recovery phrase, turn off
- [ ] Scan a "Move to phone" code with Google Authenticator
- [ ] Tray icon: left click, right click, menu
- [ ] Windows lock, sleep and sign-out all lock the vault
- [ ] A copied code pastes correctly and is gone after 30 seconds
- [ ] 150% text size, high contrast, two monitors with different scaling
- [ ] Touch screen: tap buttons and dialogs, scroll the list with a finger
- [ ] Windows 10
- [ ] Memory over a long day of real use. In a test with 50 quick locks, Task Manager stayed between 92 and 103 MB. An empty WinUI window alone needs 63 MB.

## 2. Ideas

Ask the owner before starting any of these.

- **Mac version:** [the plan](docs/mac-plan.md). Everything shared is ready. Four modules have to be written on a real Mac.
- **Sync between devices:** [the plan](docs/sync-plan.md), with questions for the owner.
- **ApexPass:** [how to start](docs/new-app.md).
- **Start with Windows:** a switch in Settings, off by default. The app has no autostart yet.
- **Download:** a GitHub release with a ready-to-run build, so people don't need the .NET SDK.
- **Automatic checks:** a GitHub Actions workflow that builds and runs the tests on every push.
- **Less memory with many accounts:** each card costs 0.5 to 0.8 MB, so 40 accounts need about 27 MB. Making cards only when they scroll into view would save most of it, but screen readers must still be able to walk through the whole list.
- **Much less memory in the tray:** close the window's process after a lock and keep a tiny one with the tray icon. Opening the app would then take as long as starting it, about half a second. Not tried yet.
- **Edit a setup key:** today you have to delete the account and add it again.
- **Matching logo:** the `.exe` icon has a dark A, the app and README have a white one.
- **Licence:** the repo is public but has none.
- **More hardening:** replace the data key when Windows Hello is turned off or the recovery phrase is replaced or removed, warn when an older copy of the vault was put back, and clear a pasted setup link from the clipboard.

## Known limits

- A version 1 vault can't be opened from a read-only folder or a full disk, because the upgrade is saved first.
- Starting the app in the moment it is closing does nothing.
- One early build sometimes failed to start. It never happened again in 60 starts of the final build. The error message now shows a code.
