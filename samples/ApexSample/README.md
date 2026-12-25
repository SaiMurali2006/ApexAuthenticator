# ApexSample

A tiny notes app made from the Apex modules, in about 250 lines without the style guide. It is three things at once:

- the **proof** that the modules work without ApexAuth,
- the **style guide**: one page with the text styles, buttons, inputs, cards and other controls. Open it from the empty list, or later from Settings,
- the **starting point** for a new app. Follow [docs/new-app.md](../../docs/new-app.md).

It isn't a product. Don't keep real notes in it.

```powershell
$env:APEXSAMPLE_DATA_DIR = "$env:TEMP\apexsample-test"
dotnet run --project samples/ApexSample
```

## What it builds on

| Module or package | For |
| --- | --- |
| Apex.App | The app's identity |
| Apex.Design | Its mark, and kinds of messages |
| Apex.Platform.Windows | Starting only once |
| Apex.Shell.Windows | The whole app around the notes |
| Apex.UI.Windows | The list and its cards, styles, animations and controls |
| Apex.Vault | Keeping the notes |
| WinUI | Screens |

## What it may touch

| What | For |
| --- | --- |
| Direct calls into Windows | One call that Microsoft's SDK adds to every app, to load WinUI |
| Environment variables | Two that the same SDK code sets for its own process |
