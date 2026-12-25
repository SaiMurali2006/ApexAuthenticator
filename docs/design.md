# Design language

How every app of the family looks, moves and speaks. This one file is enough to build an app that belongs to the family, on any system.

**The feeling:** a small, calm, premium app that is playful when you touch it.

All sizes are in px at 100% scaling.

## Where to change what

**Inside this repo, the code is the source.** Change it in one place and every app follows at its next build. Then change the row in this file: `dotnet test tests/Apex.Modules.Tests` names every row that no longer matches. It checks the tables for colours, accents, letter tiles, styles, sizes and movements. Layouts and wording are checked by reading.

| To change | Edit |
| --- | --- |
| A colour | `src/Apex.Design/ThemeColors.cs`, then its copy in `src/Apex.UI.Windows/Themes/Tokens.xaml` |
| The accents on offer, or how an accent is adjusted | `src/Apex.Design/AccentPalette.cs` |
| A movement | `src/Apex.Design/Motion.cs` |
| Text, buttons, inputs, cards, corners, heights | `src/Apex.UI.Windows/Themes/Styles.xaml` and `Tokens.xaml` |
| The list, its cards, the empty list, messages, the ring, the mark on screen | `src/Apex.UI.Windows/Controls` |
| The window, lock screen, Settings and password dialogs | `src/Apex.Shell.Windows` |
| A sentence that every app uses | `src/Apex.App/UserText.cs` |
| The name, mark, accent and words of one app | `src/ApexAuth.Core/ApexAuthApp.cs`, `src/ApexPass.Core/ApexPassApp.cs` |

A screen never holds a colour, font, text size, corner or spring of its own. A test refuses new ones.

**Outside this repo, copy this file** and build from it. Don't edit the copy. A change belongs here first, then copy the file again.

`dotnet run --project samples/ApexSample` shows the styles and controls on one page.

## What an app chooses

| Its own choice | Example |
| --- | --- |
| Its name | ApexAuth, ApexPass |
| The sign in its mark, cut out of the shield | A tick, a keyhole |
| Its default accent. The user can pick another one. | Violet `#7C73FF` |
| Two words: what people open it for, and one thing in its list. The second takes an "s" for more than one. | "codes" and "account", "passwords" and "item" |

It also has a list and dialogs of its own, made from the parts below, and can add cards to Settings.

Everything else is the same in every app: colours, type, corners, spacing, movement, the window, the lock screen, Settings, and the way it speaks.

## Colour

- Surfaces are neutral. The accent is only for things you can press or have chosen, for codes and for rings.
- Light, dark, or whatever the system uses. The system's choice is the default.
- Text has a contrast of at least 4.5:1 on everything it can sit on.
- Red is for deleting, errors, weak passwords and the last seconds of a ring, green for success, amber for "fair". A colour is never the only sign: add a word or an icon.
- In high contrast mode, use only the system's own colours.

### Fixed colours

Eight digits mean see-through, written as in CSS: `#FFFFFF0F` is white with an opacity of `0F`, about 6%. XAML puts those two digits first: `#0FFFFFFF`. On Windows the brush for `Card` is `ApexCardBrush`, and so on.

| Colour | Dark | Light | For |
| --- | --- | --- | --- |
| `Window` | `#0C0C0F` | `#FFFFFF` | Behind everything |
| `Card` | `#FFFFFF0D` | `#FFFFFF` | Cards, laid over the window |
| `CardHover` | `#FFFFFF17` | `#F6F6F9` | A card under the mouse |
| `CardStroke` | `#FFFFFF17` | `#1A1A2E1A` | The 1 px line around cards, dialogs and messages |
| `Overlay` | `#161619` | `#FFFFFF` | Dialogs, and menus where the system has no look of its own for them |
| `Toast` | `#212126` | `#FFFFFF` | Messages |
| `Track` | `#FFFFFF24` | `#1A1A2E17` | The empty part of a ring, meter, slider or switch |
| `Button` | `#FFFFFF14` | `#1A1A2E0F` | A button that isn't the main one |
| `ButtonHover` | `#FFFFFF1F` | `#1A1A2E1A` | The same under the mouse |
| `ButtonPressed` | `#FFFFFF0D` | `#1A1A2E0A` | The same while pressed, or when it can't be used |
| `Field` | `#FFFFFF0A` | `#FFFFFF` | Text fields and lists that drop down |
| `FieldStroke` | `#FFFFFF26` | `#1A1A2E2B` | The even 1 px line around them, and around a switch that is off |
| `Text` | `#FAFAFA` | `#0B0B10` | Text |
| `MutedText` | `#A1A1AA` | `#62626D` | Second lines and explanations |
| `Danger` | `#FF8F9E` | `#DC1041` | Error text, "Delete" in a menu, the last seconds of a ring |
| `DangerFill` | `#D13A50` | `#E31F46` | The button that deletes |
| `DangerFillHover` | `#C23248` | `#D6003C` | The same under the mouse |
| `DangerFillPressed` | `#AE2A3F` | `#C40036` | The same while pressed |
| `OnDangerFill` | `#FFFFFF` | `#FFFFFF` | Text on it |
| `Warning` | `#FFC24D` | `#A95B00` | A fair password |
| `Success` | `#4FD69C` | `#007F4E` | Done, copied, a good password |

The user chooses between System, Light, Dark and OLED. OLED is the dark theme on pure black, for screens that switch black pixels off. It only changes these; everything see-through follows by itself, and the accent uses the same rules with these surfaces. "System" never picks it.

| Changed colour | OLED |
| --- | --- |
| `Window` | `#000000` |
| `Overlay` | `#0C0C0E` |
| `Toast` | `#18181B` |

### The accent

The user picks any colour. Never draw with it directly: these six are made from it, once for dark and once for light.

| Accent colour | Brush on Windows | For |
| --- | --- | --- |
| `Fill` | `ApexAccentBrush` | The main button, the mark in the window |
| `FillHover` | | The main button under the mouse |
| `FillPressed` | | The main button while pressed |
| `On` | `ApexOnAccentBrush` | Text and shapes on the fill. Never write "white" instead. |
| `Text` | `ApexAccentTextBrush` | Codes, links, rings, the line around the field you type in |
| `Soft` | `ApexAccentSoftBrush` | Behind the chosen one of several, and behind the icon of an empty list |

Contrast is the ratio from WCAG 2. "Lighter" and "darker" change only the lightness L in OKLCH, by as little as it takes. Hue and chroma stay. If the result doesn't fit into sRGB, lower the chroma until it does. Lay see-through surfaces over `Window` first.

1. Make the accent lighter (dark theme) or darker (light theme) until it has 1.5:1 against `Card` and `Overlay`, so that a button always stands out.
2. `On` is white if white has at least 3:1 on that colour. Otherwise it is near-black, `#10111A`.
3. `Fill`: go on, darker under white or lighter under near-black, until `On` has 4.6:1.
4. `FillHover` and `FillPressed`: 0.035 and 0.07 of L further in the same direction as in step 3.
5. `Soft`: the accent as the user picked it, with an opacity of `29` in dark and `24` in light.
6. `Text`: the accent as the user picked it, lighter (dark theme) or darker (light theme), until it has 4.6:1 against `Window`, `Card`, `CardHover`, `Overlay`, and `Soft` laid over `Card`.

Settings offers these, and a field for any other colour. The last six columns are the results, to copy or to check your own code with. A difference of 1 in a channel is only rounding.

| Preset | Accent | Dark fill | Dark on | Dark text | Light fill | Light on | Light text |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Violet | `#7C73FF` | `#6D61EB` | `#FFFFFF` | `#8783FF` | `#6D61EB` | `#FFFFFF` | `#6355DF` |
| Blue | `#3D8BFF` | `#2271E3` | `#FFFFFF` | `#4791FF` | `#2271E3` | `#FFFFFF` | `#1466D7` |
| Teal | `#1FB6A8` | `#1FB6A8` | `#10111A` | `#1FB6A8` | `#1FB6A8` | `#10111A` | `#007A70` |
| Green | `#27C065` | `#27C065` | `#10111A` | `#27C065` | `#27C065` | `#10111A` | `#007D3C` |
| Orange | `#FFB347` | `#FFB347` | `#10111A` | `#FFB347` | `#FFB347` | `#10111A` | `#9A6400` |
| Coral | `#FF6B81` | `#FF6B81` | `#10111A` | `#FF6B81` | `#FF6B81` | `#10111A` | `#C43452` |
| Purple | `#D26AFF` | `#D26AFF` | `#10111A` | `#D26AFF` | `#D26AFF` | `#10111A` | `#A237CD` |
| Grey | `#9C9C9C` | `#9C9C9C` | `#10111A` | `#9C9C9C` | `#9C9C9C` | `#10111A` | `#6C6C6C` |

### Letter tiles

The tile in front of a list item shows the first character of its name, or "?". The same name always gets the same one of 12 colours. All numbers are unsigned with 32 bits.

```
hash = 2166136261
for each UTF-16 unit c of the name in capitals:  hash = (hash xor c) * 16777619
hash = (hash xor (hash >> 15)) * 2246822519
hue  = ((hash xor (hash >> 13)) mod 12) * 30 + 12 degrees
```

In OKLCH, the tile has L 0.3 and C 0.075 in dark, L 0.935 and C 0.042 in light. The letter has L 0.85 and C 0.12 in dark, L 0.5 and C 0.15 in light.

| Tile | Dark fill | Dark text | Light fill | Light text |
| --- | --- | --- | --- | --- |
| GitHub | `#4C1B24` | `#FFB8BF` | `#FFE1E3` | `#A6344C` |
| Example | `#292852` | `#C5C8FF` | `#E6E7FF` | `#5953B5` |

## Type

"–" means the system's own text font: `Segoe UI Variable` on Windows. Another system uses its own fonts in the same sizes and weights. Don't add a font.

| Style | Size | Line height | Weight | Font | Colour | For |
| --- | --- | --- | --- | --- | --- | --- |
| `ApexTitleText` | 26 | 34 | Bold | Segoe UI Variable Display, Segoe UI | `Text` | The title of a page |
| `ApexHeadingText` | 17 | 24 | SemiBold | Segoe UI Variable Display, Segoe UI | `Text` | A section |
| `ApexBodyText` | 14 | 20 | Normal | – | `Text` | Everything else. SemiBold for the name of an item or a setting. |
| `ApexCaptionText` | 12 | 16 | Normal | – | `MutedText` | Second lines, explanations |
| `ApexErrorText` | 12 | 16 | Normal | – | `Danger` | What went wrong and what to do next. Hidden until there is something to say. |
| `ApexCodeText` | 28 | 34 | SemiBold | Cascadia Mono, Consolas | `AccentText` | Codes, in two groups with a gap of 9 px |
| `ApexSecretText` | 16 | 24 | Normal | Cascadia Mono, Consolas | `Text` | Passwords and generated results. Breaks anywhere, because they have no spaces. |
| `ApexLetterText` | 16 | – | SemiBold | – | – | The letter on a tile |

`AccentText` is `Text` from the accent. The title of a dialog is 20 SemiBold. Text wraps; only the name and second line of a list item are cut off with "…".

## Space and corners

- Everything sits on a 4 px grid. Only the padding inside controls is set by eye.
- 16 px at the sides of a page, 32 px on a page with centred content.
- 8 px between the cards of a list, 12 px between cards in Settings, between the fields of a dialog and between the parts of a card, 16 px between separate settings in one card, 2 px between a name and its explanation.
- A corner inside another one is always smaller. Never show more than two borders inside each other.

Corners, from small to large: 5 for a check box, 8 for buttons and fields, 10 for letter tiles and for the frame around joined choices, 12 for cards and menus, 16 for dialogs, 20 for messages. The mark has 27% of its size.

## Controls

"–" means the style leaves it to the system. Padding is left, top, right, bottom. Press is the size a control shrinks to under the finger.

| Style | Corner | Height | Padding | Weight | Press | Looks |
| --- | --- | --- | --- | --- | --- | --- |
| `ApexPrimaryButton` | 8 | 36 | 16,7,16,8 | SemiBold | 0.95 | `Fill` with text in `On`. One on each page. |
| `ApexButton` | 8 | 36 | 16,7,16,8 | Normal | 0.95 | `Button` with text in `Text`, no line. Every other action. |
| `ApexDangerButton` | 8 | 36 | 16,7,16,8 | SemiBold | 0.95 | `DangerFill` with text in `OnDangerFill`. Only where something is deleted. |
| `ApexIconButton` | 8 | 36 | 0 | Normal | 0.86 | A 36 px square with a 16 px icon. No background until the mouse is over it. |
| `ApexLinkButton` | 8 | – | 12,6,12,7 | Normal | 0.95 | `AccentText`, no background. For a second choice, such as "Forgot password?" |
| `ApexTextBox` | 8 | 40 | 12,9,8,10 | Normal | – | Its name above it. While you type, a line in `AccentText` all around. |
| `ApexPasswordBox` | 8 | 40 | 12,9,8,10 | Normal | – | The same. Hold the eye on the right to see the password. |
| `CheckBox` | 5 | – | – | Normal | – | 20 px |
| `ApexCard` | 12 | – | 16 | – | – | `Card` with a 1 px line in `CardStroke`. No shadow. |
| `ApexCardSurface` | 12 | – | – | – | – | The invisible button that covers a card of the list |
| `ApexLetterTile` | 10 | 36 | – | – | – | A 36 px square in front of a list item |
| `ApexSegmentFrame` | 10 | – | 2 | – | – | The frame around joined choices, a 1 px line in `CardStroke` |
| `ApexSegment` | 8 | – | 10,7 | – | – | One of the joined choices, SemiBold |
| `ApexDialog` | 16 | – | – | – | – | `Overlay` with a 1 px line in `CardStroke` |

Sizes that the system's own controls read on Windows, from `Tokens.xaml`:

| Key | Value | For |
| --- | --- | --- |
| `ControlCornerRadius` | 8 | Every control |
| `OverlayCornerRadius` | 12 | Menus |
| `ComboBoxMinHeight` | 36 | A list that drops down |
| `TextControlThemeMinHeight` | 40 | Fields |
| `TextControlBorderThemeThicknessFocused` | 1.5 | The line around the field you type in |
| `ContentDialogMinWidth` | 352 | Dialogs are always this wide |
| `ContentDialogMaxWidth` | 352 | |
| `ContentDialogMaxHeight` | 592 | Longer content scrolls |
| `ContentDialogPadding` | 20 | |
| `ContentDialogTitleMargin` | 0,0,0,12 | |

Smaller parts:

- **On and off** is a switch at the right end of its row, without the words "On" and "Off".
- **Joined choices** (System, Light, Dark, OLED): `ApexSegment` in an `ApexSegmentFrame`, equal parts 2 px apart. The text is SemiBold. The chosen one is `Soft` with its text in `AccentText`. A row that narrows a list has no frame, and its parts are as wide as their words.
- **Colour choices:** round, 32 px, with a dot of 22 px. The chosen one has a 2 px ring in `Text`.
- **An icon inside a field,** such as the eye, has no border of its own.
- **Countdown ring:** 26 px, a line of 3 px with round ends, `AccentText` on `Track`. The gap opens clockwise from the top. `Danger` from 5 seconds on.
- **Strength meter:** four bars, 5 px high, 4 px apart. "Weak" fills one in `Danger`, "Fair" two in `Warning`, "Good" three and "Strong" four in `Success`. The word is always below.
- **A QR code** is always black on white, also in dark mode. That is the only fixed colour outside the tables.

### Icons

One set only: the system's own. On Windows that is Segoe Fluent Icons, 16 px (`ApexIcon`). Never an emoji or a typed sign such as "×" in place of an icon. The same action has the same icon in every app:

| Action | Code | Action | Code |
| --- | --- | --- | --- |
| Add | `E710` | Copy | `E8C8` |
| Settings | `E713` | Edit | `E70F` |
| Lock | `E72E` | Delete | `E74D` |
| Back | `E72B` | Next, again | `E72C` |
| More options | `E712` | Key | `E8D7` |
| Fingerprint | `E928` | QR code | `ED14` |
| Success | `EC61` | Error | `EB90` |
| Show a secret | `E7B3` | Hide it again | `ED1A` |
| Person, user name | `E77B` | Payment card | `E8C7` |
| Add to favourites | `E734` | Remove from favourites | `E8D9` |
| Favourite | `E735` | Note | `E70B` |

## Layouts

### Window

- One window, 400 × 640, that can't be resized. It opens 12 px from the bottom right corner of the free screen area, by the tray. On a Mac, open it below the menu bar icon.
- Behind everything is plain `Window`, never a see-through material: pure white and near black only look clean without the wallpaper in them. The system rounds the corners.
- The title bar is 32 px high and has no background of its own. The mark (18 px) is 16 px from the left, then 8 px, then the name in `ApexCaptionText`, SemiBold. On the right is only the button that closes.
- Closing hides the app in the tray. Only "Exit" in the tray menu or in Settings ends it.
- There are three places: the lock screen, the app's own list, and Settings.

### Lock screen

Centred, 32 px at the sides, 12 px between the parts: the mark (72 px, with 12 px more below), a title ("Unlock ApexPass"), one sentence in `MutedText`, the password, an error in `Danger`, then full-width buttons: "Unlock" as the main one, "Use Windows Hello" as a neutral one, "Forgot password?" as a link. While it works, the main button says "Unlocking…" beside a small ring. On the first start, the same page asks for a new password, twice, with the strength meter between the two fields.

### The app's list

- On top, 4 px below the title bar: a search field that fills the row, then icon buttons for Add, Settings and Lock.
- Under the search field there can be one row to narrow the list, made of joined choices. Folders, of which there can be many, are a drop-down list at its right end. The row is hidden while the list is empty.
- Below it, the cards. A card is one big button that does the most useful thing, such as copying. Padding is 14, 13, 11, 11.
- Inside a card: a letter tile (36 px, corners of 10, a 16 px SemiBold letter), 12 px, then the name in SemiBold with the second line below it. What the app is about, such as the code, comes under that.
- A card without that second row is compact: 60 px high, padding 14, 12, 11, 12, with everything on one line. A card can have icon buttons of its own on the right. "More options" is then to the right of them.
- "More options" is a 32 px icon button at the top right of the card. It shows when the mouse is over the card or the keyboard is on it, and always on a compact card. A right click opens the same menu.
- A favourite has a 12 px star in `AccentText` (`ApexBadgeIcon`) on the top right corner of its letter tile, and comes first in the list.
- In a menu, "Delete" comes last, after a line, in `Danger`.
- **Nothing in the list yet:** a 72 px tile in `Soft` with corners of 16 and a 30 px icon, a title that says what to do ("Add your first account"), one sentence, the main button, and a neutral one.
- **Nothing found:** "No matches for “bank”" and a button "Clear search", or only "No matches" if nothing was typed.

### Settings

- "Back" as an icon button, then the title "Settings".
- Sections in this order: Appearance, Security, Backup, the app's own cards, About. Each is an `ApexHeadingText` with one card below it.
- A setting is a name in SemiBold with an explanation in `ApexCaptionText` below it, and its switch or list at the right end. Buttons are neutral and as wide as the card.
- A choice applies at once. There is no "Save".

### Dialogs

- 352 px wide, 20 px of padding, with the rest of the window dimmed. Title, content, then buttons of equal width, 8 px apart: the main one on the left, "Cancel" on the right.
- Enter presses the main button, Escape cancels. A dialog that deletes has a red button and no answer to Enter.
- An error is shown inside the dialog, below the field it is about. The dialog stays open and keeps what was typed.
- Settings that few people need are behind "More options", which opens in place.
- The 12 words of a recovery phrase are in a card with two columns, read downwards: the numbers in `MutedText`, the words in SemiBold.
- Hiding the window or locking closes a dialog.

### Messages

A pill at the bottom centre, 20 px from the edge: `Toast`, a line in `CardStroke`, a soft shadow, at least 40 px high, padding 14, 9, 18, 10. A 16 px icon in `Success`, `Danger` or `AccentText`, 10 px, then at most three lines of text, 290 px wide. It stays 0.06 seconds for each character, but at least 1.8 seconds, or 4 for an error. There is only one at a time, and it never blocks a click.

## Motion

Springs, never linear, and nothing takes longer than about half a second. A ring that tells the time is the only thing that moves evenly. When the system's animations are off, everything goes straight to its end, and a ring moves once a second.

A spring has a damping (the lower below 1, the more it bounces) and a period. One bounce takes about 6.3 periods. It has settled after about 4 × period ÷ damping.

| Spring | Damping | Period | For |
| --- | --- | --- | --- |
| `Rise` | 0.62 | 60 ms | Something appears and rises into place |
| `Grow` | 0.55 | 55 ms | It also grows, such as a dialog |
| `Press` | 0.9 | 16 ms | A control goes down under the finger |
| `Release` | 0.42 | 45 ms | It comes back with a bounce |
| `Pulse` | 0.42 | 45 ms | A short swell, for "yes, again" |
| `Roll` | 0.5 | 42 ms | A new digit of a code rises into place |
| `Spin` | 0.7 | 75 ms | The arrow of "next code" turns once |
| `SwapOut` | 1 | 30 ms | What "Copied" covers moves away, without a bounce |
| `SwapIn` | 0.5 | 45 ms | "Copied" arrives, and later what it covered |
| `Pop` | 0.4 | 45 ms | Its tick grows |
| `Fill` | 0.6 | 50 ms | A bar of the strength meter fills from the left |
| `Empty` | 1 | 25 ms | It empties, without a bounce |
| `Shake` | 0.17 | 15 ms | Sideways, for a wrong password |
| `Open` | 0.72 | 42 ms | A section opens and takes everything below along |
| `Close` | 0.99 | 28 ms | It closes, faster and without a bounce |

| Movement | Value | For |
| --- | --- | --- |
| `FadeInMs` | 160 ms | Fading in, along with `Rise` |
| `FadeOutMs` | 130 ms | Fading out while it leaves |
| `HoverMs` | 120 ms | A card lights up under the mouse |
| `RiseBy` | 14 px | How far below its place a page or card starts |
| `PageRiseBy` | 24 px | Settings, which covers another page |
| `DialogRiseBy` | 18 px | A dialog |
| `DialogGrowFrom` | 0.86 | Its size at the start |
| `ToastRiseBy` | 26 px | A message |
| `ToastGrowFrom` | 0.86 | Its size at the start |
| `WindowRiseBy` | 28 px | The window |
| `WindowGrowFrom` | 0.96 | Its size at the start |
| `DropBy` | 8 px | How far something drops while it leaves |
| `ToastDropBy` | 10 px | The same for a message |
| `StaggerMs` | 35 ms | Between two cards of a list that appears |
| `StaggeredItems` | 10 | After this many, the rest of the list comes together |
| `WordRiseBy` | 10 px | A word of a recovery phrase |
| `WordDelayMs` | 60 ms | Before the first of the 12 words |
| `WordStaggerMs` | 20 ms | Between two words |
| `PressedButton` | 0.95 | The size of a button while pressed |
| `PressedCard` | 0.97 | The size of a card while pressed |
| `RollBy` | 9 px | How far below its place a new digit starts |
| `RollStaggerMs` | 16 ms | Between two new digits |
| `RollFadeMs` | 110 ms | A new digit fades in |
| `RollFadeFrom` | 0.35 | Its opacity at the start |
| `SwapOutBy` | 10 px | How far the covered text moves away |
| `SwapOutMs` | 90 ms | It fades out |
| `SwapInBy` | 14 px | How far away "Copied" starts |
| `SwapInMs` | 140 ms | It fades in |
| `PopFrom` | 0.3 | The size of the tick at the start |
| `CopiedMs` | 1100 ms | "Copied" stays this long |
| `MakeRoomMs` | 220 ms | Cards glide out of the way of a dragged one |
| `FillStaggerMs` | 40 ms | Between two bars of the strength meter that fill |
| `RingColorMs` | 250 ms | A ring turns red |

Fading in follows the curve `cubic-bezier(0.2, 0.7, 0.3, 1)`, leaving `cubic-bezier(0.4, 0, 1, 0.7)`.

| Moment | What moves |
| --- | --- |
| The window opens | Rises 28 px and grows from 0.96 |
| A page or a card appears | Rises 14 px, Settings 24 px |
| A dialog opens | Rises 18 px and grows from 0.86 |
| The 12 words appear | Each rises 10 px, 20 ms after the one before |
| A message comes and goes | Rises 26 px and grows from 0.86, leaves by dropping 10 px |
| Press and release | Down to the size under [Controls](#controls), 0.97 for a card, and back to 1 |
| Something is copied | A tick grows from 0.3, and "Copied" stands in for the code, or for the second line of a compact card, for 1.1 seconds. Copied again, the tick pulses. |
| A code changes | Each new digit rises 9 px, 16 ms after the one before. It is never fainter than 35%, so the code stays readable. |
| "Next code" is pressed | Its arrow turns once |
| A password gets stronger or weaker | The bars of the meter fill one after the other, 40 ms apart, and empty together |
| A wrong password | The field or the error shakes |
| A card is dragged | The others glide out of the way in 220 ms |

`Pulse` and `Shake` start at rest with a push: 3 per second for the size, which swells to about 1.08, and 700 px per second sideways, which swings about 8 px.

### The same spring on another system

`d` is the damping, `p` the period in ms.

| System | Spring |
| --- | --- |
| SwiftUI | `.spring(response: 2 * .pi * p / 1000, dampingFraction: d)` |
| Mass, stiffness and damping, as in Core Animation and most web libraries | mass `1`, stiffness `1000000 / (p * p)`, damping `2000 * d / p` |
| Jetpack Compose | `spring(dampingRatio = d, stiffness = 1000000f / (p * p))` |
| WinUI | `DampingRatio = d`, `Period = p` |

Anywhere else, this says how much of the way is left: 1 at the start, below 0 while it swings past the end. The position is `to + (from - to) * left(ms, d, p)`.

```js
function left(ms, d, p) {
  const t = ms / p, f = Math.sqrt(1 - d * d);
  if (d === 1) return Math.exp(-t) * (1 + t);
  return Math.exp(-d * t) * (Math.cos(f * t) + d / f * Math.sin(f * t));
}
left(100, 0.62, 60); // 0.364
```

## Words

- Short and plain. Sentence case, also on buttons and titles. No jargon and no exclamation marks.
- An error says what to do next. If nothing was lost, say so.
- Ask before deleting. Name what will be gone, and what that means.
- A button says what it does. The way out is "Cancel".
- Say "you" and "your". The app talks about itself by its name.

| Good | Bad |
| --- | --- |
| Add your first account | No Data Available |
| That password isn't right. | Error: authentication failed! |
| Windows Hello didn't work. Use your master password. | Biometric verification error 0x8009 |
| Use at least 10 characters. | Invalid password |
| The change wasn't saved. The file couldn't be read or written. Check the disk and try again. | Oops, something went wrong! |
| "Delete GitHub?" with the buttons "Delete" and "Cancel" | "Are you sure?" with the buttons "OK" and "Cancel" |
| Copied | The code has been successfully copied to the clipboard. |

## For everyone

- Everything works with the keyboard, and you can always see where you are. Escape goes back one step: it clears the search, then leaves the page, then hides the window. Ctrl+F or just typing starts a search, and the down arrow goes to the list.
- A button with only an icon has a name for screen readers and a tooltip, both with the same words.
- A card reads as one sentence, with its place in the list ("2 of 5"). Letter tiles, marks and other decoration are silent.
- Errors and messages are read out when they appear.
- Every page scrolls, and nothing is cut off at 150% text size.
- In high contrast mode, cards and tiles have a visible line instead of a fill.

## App marks

A rounded square in the accent with a shield on it, in `On`. Flat: no gradient, shine, outline or shadow.

- **The apex**, the raised top of the shield, stands for the family. It and the body are exactly the same in every app.
- **The sign** cut out of the body says what the app is for: a tick for ApexAuth, a keyhole for ApexPass. One bold, simple shape, between 12 and 20 across and 15 and 24 down on a 32 × 32 canvas, with no part thinner than 1.7.
- As an icon, the square leaves 3.5% free on every side, at least 1 px. Its corners are 27% of its size.
- The mark in the window uses `Fill`. The tray and window icon use the accent as the user picked it and change with it. Their shape is white or near-black by step 2 [above](#the-accent).

In this repo, the shield is in `src/Apex.Design/AppMark.cs`, and an app only gives it the path of its sign. The two logos in `docs/images` and the two `Assets/AppIcon.ico` are copies: make them again when the shield or a sign changes.

## Changelog

Add a line when type, colour, shape or movement changes.

| Date | What changed |
| --- | --- |
| 2026-12-25 | Darker and whiter. The dark window is nearly black and the light one pure white, both without Mica. Thin lines are a little stronger, text is closer to black and white, and the letter tiles in dark are deeper with brighter letters. New: an OLED theme on pure black. |
| 2026-12-25 | A fresher look. Light: a nearly white window with white cards instead of see-through cards on grey, brighter accent, red, amber and green, and paler letter tiles. Dark: the window, dialogs and messages are a little darker and bluer. The window keeps its own colour whatever the wallpaper, and a button that isn't the main one has a soft fill instead of a line. Fields and lists have the same thin line on all sides, without the darker one below. |
| 2026-12-25 | New marks: a shield with a raised top that every app shares, with a tick for ApexAuth and a keyhole for ApexPass, instead of the letters "A" and "P". |
| 2026-12-25 | The list, its cards and the empty list are shared by every app, and every movement has a name in the tables. New: a compact card, a filter row under the search field, `ApexSecretText` for passwords. ApexAuth looks the same as before. |
| 2026-12-24 | This file became complete enough to hand to another project, and tests compare its tables with the code. The page about the older look is gone. The look itself did not change. |
| 2026-12-23 | This page became the design language of the family. Colours, contrast, movements and marks moved to `Apex.Design`, so that other systems can share them. The look itself did not change. |
| 2026-12-23 | Recovery phrase: text link style for second choices, and the 12 words in a card with two columns. |
| 2026-12-23 | "More options" grows on a spring and takes the dialog along. Dialogs start at 0.86. |
| 2026-12-23 | ApexAuth 2.0 in WinUI 3: neutral surfaces, Segoe UI Variable, corners 8 / 12 / 16, countdown ring, springs instead of `ElasticEase`. |
| 2026-05-25 | The first design language, for the apps in WPF: surfaces tinted by the accent, bold text everywhere, corners from 8 to 18. ApexAuth 2.0 replaced it. |
