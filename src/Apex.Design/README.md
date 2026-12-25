# Apex.Design

The look and feel of the family as numbers: colours, the accent palette, movement, letter tiles and app marks. There is no UI framework in it, so Windows and Mac apps share one source.

The rules behind the numbers are in [docs/design.md](../../docs/design.md).

## What it promises

- Text is readable, at least 4.5:1, for any accent colour a user picks, in every theme. A test tries thousands of accents.
- No movement takes longer than half a second.
- An app's icon has the same shape everywhere: title bar, lock screen, tray or menu bar.

## Read it in this order

| File | What it does |
| --- | --- |
| `ThemeColors.cs` | Every fixed colour: light, dark and OLED. **Change colours here.** |
| `AccentPalette.cs` | Button, text and chip colours made from one accent, and the colours offered in Settings |
| `Motion.cs` | Every shared spring and time. **Change movement here.** `Spring.Left` gives the position for systems without springs. |
| `AvatarColors.cs` | The tile with a letter in front of a list item |
| `AppMark.cs` | The shield of the family, with an app's own sign in it |
| `ColorMath.cs`, `Rgba.cs` | Contrast and colour conversion |

## Use it

```csharp
AccentPalette palette = ThemeColors.Dark.Accent(accent);
double height = from + (to - from) * (1 - Motion.Open.Left(milliseconds));
```

A new app adds one `AppMark` with its sign. See `ApexAuthApp.cs` for the tick and `SampleHost.cs` for a dot.

## Change it

`src/Apex.UI.Windows/Themes/Tokens.xaml` repeats the colours, because XAML can't read them. `tests/Apex.Modules.Tests` fails when the two differ. A theme file for another system needs the same check.

## What it builds on

Nothing.

## What it may touch

Nothing.

## Check it

```powershell
dotnet test tests/Apex.Design.Tests
```
