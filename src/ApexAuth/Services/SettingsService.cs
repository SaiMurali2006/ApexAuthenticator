namespace ApexAuth.Services;

public enum ThemeChoice { System, Light, Dark }

public sealed class SettingsService(string directory)
{
    public const string DefaultAccent = "#7C73FF";
    public static readonly int[] AutoLockOptions = [1, 5, 15, 30];

    public string FilePath { get; } = Path.Combine(directory, "settings.json");
    public ThemeChoice Theme { get; set; } = ThemeChoice.System;
    public string Accent { get; set; } = DefaultAccent;
    public int AutoLockMinutes { get; set; } = 5;

    // Falls back to the old theme.json (Mode, Accent) when settings.json is missing. Invalid values become defaults.
    public void Load() => throw new NotImplementedException();
    public void Save() => throw new NotImplementedException();
}
