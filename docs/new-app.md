# Make a new app of the family

Start from `samples/ApexSample`. It is a whole app in about 250 lines, plus a page that shows every style: lock screen, Settings, backups, recovery phrase, Windows Hello, tray icon and auto-lock come from the shell.

Two real apps are made this way. Look at them when a step is unclear:

| App | Windows | Without Windows |
| --- | --- | --- |
| ApexAuth, an authenticator | `src/ApexAuth` | `src/ApexAuth.Core` |
| ApexPass, a password manager | `src/ApexPass` | `src/ApexPass.Core` |

On this page the new app is called ApexNew.

## 1. Copy the sample

Copy `samples/ApexSample` to `src/ApexNew` and rename the project and the namespace. In the project file, fix the paths to the other projects. Then add it to the solution:

```powershell
dotnet sln ApexAuth.sln add src/ApexNew
```

Put steps 2 to 4, and every rule the app has, in a second project without Windows, `ApexNew.Core`. A Mac version can then use it as it is.

Add the app to `Apps` in `tests/Apex.Modules.Tests/Module.cs` and to the project file beside it. From then on the checks look at it too.

## 2. Say who the app is

ApexPass says it like this, in `ApexPassApp.cs`:

```csharp
public static AppIdentity Identity { get; } = new("ApexPass", "#7C73FF", "passwords", "item");
```

- The **name** is part of the encryption and of the data folder. Choose it once. After the first real vault it can never change.
- The colour is the accent the app starts with. The user can pick another one.
- The last two words fill in shared sentences, such as "Enter your master password to see your passwords." and "3 items added." The second word takes an "s" for more than one.

## 3. Draw the mark

The shield is the same in every app. Yours only needs a sign to cut out of it: `new AppMark("…")` with a path on a 32 × 32 canvas, made of `M`, `L`, `C` and `Z`. `ApexAuthApp.cs` has a tick, `ApexPassApp.cs` a keyhole, `SampleHost.cs` a dot.

## 4. Say what the vault holds

A plain class, and a `VaultItems<…>` that describes it. The sample has the smallest one, in `Note.cs`:

```csharp
public sealed class Note
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public byte[] Text { get; set; } = [];
}
```

- Every secret is a `byte[]` and is returned by `SecretsOf`. That is what gets wiped when the vault locks.
- `Validate` refuses anything the app couldn't show again. It runs before each save and after each read.
- `ListName` is part of the file format: "accounts" in ApexAuth, "entries" in ApexPass. It can't change once people use the app.
- Unknown fields in a file are refused, so a new field needs thought: older versions of the app won't open the file any more.
- Write one vault with fixed content, store it in the tests, and never regenerate it.

## 5. Make the view

A `UserControl` with `IHomeView`:

- `SetActive(false)` means nobody can see the view. Stop timers and take secrets off the screen.
- `GoBack()` is Escape. Return true if there was something to close, such as a search.

The view shows and asks. Whatever decides something, such as reading a form, belongs in `ApexNew.Core` with a test.

Use the `Apex…` styles, `Springs` for movement and the calls on the shell for everything else:

```csharp
_host.Run(async () =>
{
    if (!await _host.ConfirmIdentityAsync("Show password", "Enter your master password to show it.")) return;
    …
});
```

The look and the wording are in [design.md](design.md). A test refuses a colour, font, text size, corner or movement that a view sets for itself.

## 6. Try it

```powershell
$env:APEXNEW_DATA_DIR = "$env:TEMP\apexnew-test"
$env:APEXNEW_ALLOW_CAPTURE = "1"
dotnet run --project src/ApexNew
```

Both only work in Debug builds. Always set the first one, so that tests never touch a real vault.

## Before people use it

- [ ] A stored vault in the tests that must always open
- [ ] Create, lock, unlock, change password, recover, back up and restore, all tried in the running app
- [ ] Every control works with the keyboard and has a name for screen readers
- [ ] Light, dark, high contrast and 150% text size
- [ ] A README in each new module, like the others. `tests/Apex.Modules.Tests` compares it with the code.
- [ ] No secret in a log, an error message or a `string` field

## What isn't here yet

- **Clearing secrets from text boxes.** WinUI text boxes hold a `string`. Keep that moment as short as possible.
- **Filling in passwords in a browser** needs a browser extension and a safe way to talk to it. That is a module of its own, with its own review.
- **Sync:** [sync-plan.md](sync-plan.md).
