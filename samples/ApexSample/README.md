# ApexSample

A tiny notes app made from the Apex modules, in about 250 lines. It is three things at once:

- the **proof** that the modules work without ApexAuth,
- the **style guide**: its page shows the text styles, buttons, inputs and controls,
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
| Apex.Design | Its mark, and the letter tile on the style page |
| Apex.Platform.Windows | Starting only once |
| Apex.Shell.Windows | The whole app around the notes |
| Apex.UI.Windows | Styles, animations and controls |
| Apex.Vault | Keeping the notes |
| WinUI | Screens |

## What it may touch

| What | For |
| --- | --- |
| Direct calls into Windows | One call that Microsoft's SDK adds to every app, to load WinUI |
| Environment variables | Two that the same SDK code sets for its own process |
