# Apex.UI.Windows

The family's look and feel in WinUI 3: theme, control styles, spring animations and shared controls. The namespace is `Apex.UI`.

It never sees a vault or a secret. The rules it follows are in [docs/design.md](../../docs/design.md); colours and movement come from [Apex.Design](../Apex.Design/README.md).

**On a Mac** this module is written again, as `Apex.UI.Mac`, with the same numbers from Apex.Design.

## Read it in this order

| File | What it does |
| --- | --- |
| `Themes/Tokens.xaml` | Colours, corner radii and sizes. A copy of `ThemeColors`; a test compares the two. |
| `Themes/Styles.xaml` | The `Apex…` styles for buttons, text, inputs, choices, icons, cards and dialogs |
| `Themes/ThemeService.cs` | Light, dark, high contrast and the accent, for our styles and WinUI's own controls |
| `Themes/DialogChrome.cs` | What WinUI's dialog template has no setting for |
| `Motion/Springs.cs`, `Motion/Bounce.cs` | Plays the movements of `Apex.Design.Motion`. Off when Windows animations are off. |
| `Controls/ItemList.xaml.cs` | The main screen of an app: search, buttons, a filter row, and a list that can be sorted by hand |
| `Controls/ItemCard.xaml.cs`, `Controls/ItemAction.cs` | One entry of the list, and one line of its menu |
| `Controls/EmptyState.xaml.cs` | What the list shows before there is anything in it |
| `Controls/CardReorder.cs` | Dragging a card to another place |
| `Controls/` | Also `CountdownRing`, `SpringExpander`, `ToastHost`, `Logo`, and `ViewHelpers` |

## Use it

In `App.xaml`, after `XamlControlsResources`:

```xml
<ResourceDictionary Source="ms-appx:///Apex.UI.Windows/Themes/Tokens.xaml"/>
<ResourceDictionary Source="ms-appx:///Apex.UI.Windows/Themes/Styles.xaml"/>
```

```xml
<Button Content="Save" Style="{StaticResource ApexPrimaryButton}"/>
```

Run `samples/ApexSample` to see the styles and controls. Something new belongs there too.

### A list

The app says what is in the list, in which order, and how to make a card. The list does the rest: search field, empty state, "No matches", entrance, keyboard and dragging.

```csharp
List.Matches = (id, search) => _notes[id].Title.Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase);
List.Show([.. notes.Select(note => note.Id)], id =>
{
    var card = new ItemCard(id);
    card.SetText(_notes[id].Title, "");
    card.Invoked += _ => Open(id);
    return card;
});
```

- **A card exists only near the visible part**, because each one needs about half a megabyte. The list asks for a card again whenever it needs one, also much later, so the function has to return a complete one. `Cards` holds only those that exist right now.
- When the content of an entry changed, call `Show` and then `Renew` for that entry.
- `Matches` is asked for every entry, with or without a card. It gets the search text and also has to check the app's own filter. After changing the filter, set `FilterActive` and call `Refilter`.
- A ring in `Trailing` belongs to the card, so a click on it invokes the card. A button, or a panel with buttons, works on its own.

## Change it

- Colours in views are always `{ThemeResource Apex…Brush}`, or `Tokens.Brush` in code. Never a hex value.
- When a WinUI control should use one of our colours, add its key to `SharedKeys` in `ThemeService.cs`. An alias in `Tokens.xaml` can get stuck on the wrong theme, so a test refuses them.
- An element with a `Translation` can't also be animated by `Springs`: WinUI then stops sending it mouse clicks. Debug builds stop with a message. That is why each card of a list sits in a frame: dragging moves the frame, springs move the card.

## What it builds on

| Module or package | For |
| --- | --- |
| Apex.Design | The colours, the movements and the app's mark |
| WinUI | Controls and animations |

## What it may touch

Nothing.

## Check it

`dotnet run --project samples/ApexSample`, and look. The colour copy is checked by `tests/Apex.Modules.Tests`, contrast and movement by `tests/Apex.Design.Tests`.
