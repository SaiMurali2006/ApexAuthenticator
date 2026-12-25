namespace Apex.Shell;

// A card that an app adds to Settings: a heading, a sentence and a button.
// The button is off while the vault is empty, unless NeedsItems is false.
public sealed record SettingsCard(string Title, string Description, string Button, Func<Task> Run, bool NeedsItems = true);
