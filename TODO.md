# To do

Work from top to bottom. Read [CLAUDE.md](CLAUDE.md) first. Remove an item when it is done and checked in the running app.

## 1. Check by hand

None of this has been tested on a real device:

- [ ] Windows Hello: turn on, lock, unlock, cancel, confirm a new recovery phrase, turn off
- [ ] Scan a "Move to phone" code with Google Authenticator
- [ ] Tray icon: left click, right click, menu
- [ ] Windows lock, sleep and sign-out all lock the vault
- [ ] A copied code pastes correctly and is gone after 30 seconds
- [ ] 150% text size, high contrast, two monitors with different scaling
- [ ] Touch screen: tap buttons and dialogs, scroll the list with a finger
- [ ] Windows 10
- [ ] Memory over a long day. It grew from 160 to 194 MB over 22 quick locks and was levelling off.

## 2. Ideas

Ask the owner before starting any of these.

- **Start with Windows:** a switch in Settings, off by default. The app has no autostart yet.
- **Download:** a GitHub release with a ready-to-run build, so people don't need the .NET SDK.
- **Automatic checks:** a GitHub Actions workflow that builds and runs the tests on every push.
- **Edit a setup key:** today you have to delete the account and add it again.
- **Matching logo:** the `.exe` icon has a dark A, the app and README have a white one.
- **Licence:** the repo is public but has none.
- **More hardening:** replace the data key when Windows Hello is turned off or the recovery phrase is replaced or removed, warn when an older copy of the vault was put back, and clear a pasted setup link from the clipboard.

## Known limits

- A version 1 vault can't be opened from a read-only folder or a full disk, because the upgrade is saved first.
- Starting the app in the moment it is closing does nothing.
- One early build sometimes failed to start. It never happened again in 60 starts of the final build. The error message now shows a code.
