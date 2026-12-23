# Design language

How every app of the family looks, moves and speaks. Run `dotnet run --project samples/ApexSample` to see all of it on one page.

[otherCLAUDE.md](../otherCLAUDE.md) describes the older WPF look, which ApexPass still used on 2026-12-23. New work follows this page.

**The feeling:** a small, calm, premium app that is playful when you touch it.

## Shape of an app

- One window, 400 × 640, at the bottom right by the tray. It hides instead of closing.
- Content reaches into the title bar. The app's mark (18 px) and name are at the top left.
- Three places: lock screen, the app's own list, Settings. The first and last come from the shell.
- One primary button per view.

## Colour

Decided in `src/Apex.Design/ThemeColors.cs`, for light and dark.

- Surfaces are neutral. The accent is only for things you can press, for codes and for rings.
- The default accent is violet `#7C73FF`. The user can pick any colour.
- Text always has a contrast of at least 4.5:1. `AccentPalette` moves an accent lighter or darker until it does, and a test tries thousands of colours.
- Red is for deleting and errors, green for success, amber for "fair". Never use colour as the only sign: add a word or an icon.
- High contrast mode uses the system's own colours.

## Type

| Use | Style | Font |
| --- | --- | --- |
| Page title | `ApexTitleText` | Segoe UI Variable, Bold |
| Heading | `ApexHeadingText` | Segoe UI Variable, SemiBold |
| Text | `ApexBodyText` | Segoe UI Variable, Normal |
| Small text | `ApexCaptionText` | Segoe UI Variable, Normal, muted |
| Codes | `ApexCodeText` | Cascadia Mono, SemiBold 28 |

Another system uses its own system font in the same weights.

## Space and corners

- Spacing on a 4 px grid. 16 px at the sides of a page, 12 px between cards and fields.
- Corners: 8 for buttons and inputs, 12 for cards, 16 for dialogs. Letter tiles 10. The app mark is 27% of its size.

## Motion

Springs, never linear. Nothing takes longer than about 500 ms. The values are in `src/Apex.Design/Motion.cs`, for every system. Everything stops when the system's animations are off.

One bounce takes about 6.3 periods.

| Moment | What happens | Damping | Period |
| --- | --- | --- | --- |
| Something appears | Fades in over 160 ms and rises 14 px | 0.62 | 60 ms |
| A dialog opens | Rises 18 px and grows from 0.86 | 0.62 / 0.55 | 60 / 55 ms |
| A list appears | Each card 35 ms after the one before, for the first ten | as above | |
| Press | Shrinks to 0.95 (buttons), 0.97 (cards) or 0.86 (icon buttons) | 0.9 | 16 ms |
| Release | Springs back with a bounce | 0.42 | 45 ms |
| A code changes | A small pulse | 0.42 | 45 ms |
| Wrong password | A short sideways shake | 0.17 | 15 ms |
| "More options" opens | The section grows and moves the rest along | 0.72 | 42 ms |
| "More options" closes | Faster, without a bounce | 0.99 | 28 ms |
| Something leaves | Fades and drops within 130 ms | none | |

## Words

- Short and plain. Sentence case. No jargon and no exclamation marks.
- An error says what to do next: "That password isn't right." or "Windows Hello didn't work. Use your master password."
- Ask before deleting, and name what will be gone. The button says what it does: "Delete", not "OK".
- Shared sentences are in `src/Apex.App/UserText.cs`. An app gives its own words for its content through `AppIdentity`: "codes" and "account", or "passwords" and "login".

## For everyone

- Everything works with the keyboard. Escape goes back, Enter confirms.
- A button with only an icon has an `AutomationProperties.Name` and a tooltip.
- Messages are announced to screen readers.
- Pages scroll at 150% text size.

## App marks

A rounded square in the accent colour with one bold, simple shape in white or near-black. ApexAuth has an "A". Every app draws its own shape in one `AppMark` class, which is then used for the title bar, the lock screen and the tray.

## Changelog

Add a line when type, colour, shape or movement changes.

| Date | What changed |
| --- | --- |
| 2026-12-23 | This page became the design language of the family. Colours, contrast, movements and marks moved to `Apex.Design`, so that other systems can share them. The look itself did not change. |
| 2026-12-23 | Recovery phrase: text link style for second choices, and the 12 words in a card with two columns. |
| 2026-12-23 | "More options" grows on a spring and takes the dialog along. Dialogs start at 0.86. |
| 2026-12-23 | ApexAuth 2.0 in WinUI 3: neutral surfaces, Segoe UI Variable, corners 8 / 12 / 16, countdown ring, springs instead of `ElasticEase`. |
