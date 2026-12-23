using System.Text.Json;

namespace ApexAuth.Services;

public enum ThemeChoice { System, Light, Dark }

public sealed class SettingsService(string directory)
{
    public const string DefaultAccent = "#7C73FF";
    public static readonly int[] AutoLockOptions = [1, 5, 15, 30];
    private const int DefaultAutoLockMinutes = 5;

    public string FilePath { get; } = Path.Combine(directory, "settings.json");
    public ThemeChoice Theme { get; set => field = Enum.IsDefined(value) ? value : ThemeChoice.System; } = ThemeChoice.System;
    // Always "#RRGGBB"; anything else becomes the default.
    public string Accent { get; set => field = NormaliseAccent(value) ?? DefaultAccent; } = DefaultAccent;
    public int AutoLockMinutes { get; set => field = AutoLockOptions.Contains(value) ? value : DefaultAutoLockMinutes; } = DefaultAutoLockMinutes;

    // Falls back to the old theme.json (Mode, Accent) when settings.json is missing. Invalid values become defaults.
    public void Load()
    {
        if (File.Exists(FilePath)) Read(FilePath, nameof(Theme));
        else Read(Path.Combine(directory, "theme.json"), "Mode");
    }

    // A failed write is not an error: the choice still applies to this session and is written again on the next change.
    public void Save()
    {
        var temporary = FilePath + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write))
            {
                using (var writer = new Utf8JsonWriter(file, new JsonWriterOptions { Indented = true }))
                {
                    writer.WriteStartObject();
                    writer.WriteString(nameof(Theme), Theme.ToString());
                    writer.WriteString(nameof(Accent), Accent);
                    writer.WriteNumber(nameof(AutoLockMinutes), AutoLockMinutes);
                    writer.WriteEndObject();
                }
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, FilePath, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private void Read(string path, string themeName)
    {
        (Theme, Accent, AutoLockMinutes) = (ThemeChoice.System, DefaultAccent, DefaultAutoLockMinutes);
        try
        {
            using var file = File.OpenRead(path);
            using var document = JsonDocument.Parse(file);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return;
            if (root.TryGetProperty(themeName, out var theme) && theme.ValueKind == JsonValueKind.String && Enum.TryParse(theme.GetString(), ignoreCase: true, out ThemeChoice choice)) Theme = choice;
            if (root.TryGetProperty(nameof(Accent), out var accent) && accent.ValueKind == JsonValueKind.String) Accent = accent.GetString()!;
            if (root.TryGetProperty(nameof(AutoLockMinutes), out var minutes) && minutes.ValueKind == JsonValueKind.Number && minutes.TryGetInt32(out var value)) AutoLockMinutes = value;
        }
        // InvalidOperationException: a string with broken escapes.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException) { }
    }

    private static string? NormaliseAccent(string value)
    {
        var digits = value.StartsWith('#') ? value[1..] : value;
        return digits.Length == 6 && digits.All(char.IsAsciiHexDigit) ? "#" + digits.ToUpperInvariant() : null;
    }
}
