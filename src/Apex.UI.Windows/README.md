# Apex.UI.Windows

The family's look and feel in WinUI 3: theme, control styles, spring animations and shared controls. The namespace is `Apex.UI`.

It never sees a vault or a secret. The rules it follows are in [docs/design.md](../../docs/design.md); colours and movement come from [Apex.Design](../Apex.Design/README.md).

**On a Mac** this module is written again, as `Apex.UI.Mac`, with the same numbers from Apex.Design.

## Read it in this order

| File | What it does |
| --- | --- |
| `Themes/Tokens.xaml` | Colours, corner radii and sizes. A copy of `ThemeColors`; a test compares the two. |
| `Themes/Styles.xaml` | The `Apex…` styles for buttons, text, inputs, cards and dialogs |
| `Themes/ThemeService.cs` | Light, dark, high contrast and the accent, for our styles and WinUI's own controls |
| `Themes/DialogChrome.cs` | What WinUI's dialog template has no setting for |
| `Motion/Springs.cs`, `Motion/Bounce.cs` | Plays the movements of `Apex.Design.Motion`. Off when Windows animations are off. |
| `Controls/` | `CountdownRing`, `SpringExpander`, `ToastHost`, `Logo`, and `ViewHelpers` |

## Use it

In `App.xaml`, after `XamlControlsResources`:

```xml
<ResourceDictionary Source="ms-appx:///Apex.UI.Windows/Themes/Tokens.xaml"/>
<ResourceDictionary Source="ms-appx:///Apex.UI.Windows/Themes/Styles.xaml"/>
```

```xml
<Button Content="Save" Style="{StaticResource ApexPrimaryButton}"/>
```

Run `samples/ApexSample` to see the styles and controls on one page. Something new belongs there too.

## Change it

- Colours in views are always `{ThemeResource Apex…Brush}`, or `Tokens.Brush` in code. Never a hex value.
- When a WinUI control should use one of our colours, add its key to `SharedKeys` in `ThemeService.cs`. An alias in `Tokens.xaml` can get stuck on the wrong theme, so a test refuses them.
- An element with a `Translation` can't also be animated by `Springs`: WinUI then stops sending it mouse clicks. Debug builds stop with a message.

## What it builds on

| Module or package | For |
| --- | --- |
| Apex.Design | The colours, the movements and the app's mark |
| WinUI | Controls and animations |

## What it may touch

Nothing.

## Check it

`dotnet run --project samples/ApexSample`, and look. The colour copy is checked by `tests/Apex.Modules.Tests`, contrast and movement by `tests/Apex.Design.Tests`.
