using System.Text.Json;
using Apex.Design;

namespace Apex.App;

// settings.json next to the vault. Holds how the app looks and when it locks, never a secret.
public sealed class AppSettings
{
    public static readonly int[] AutoLockOptions = [1, 5, 15, 30];
    private const int DefaultAutoLockMinutes = 5;

    private readonly string _directory;
    private readonly string _defaultAccent;

    public AppSettings(string directory, string defaultAccent)
    {
        (_directory, _defaultAccent) = (directory, defaultAccent);
        FilePath = Path.Combine(directory, "settings.json");
        Accent = defaultAccent;
    }

    public string FilePath { get; }
    public ThemeChoice Theme { get; set => field = Enum.IsDefined(value) ? value : ThemeChoice.System; } = ThemeChoice.System;
    // Always "#RRGGBB"; anything else becomes the default.
    public string Accent { get; set => field = Rgba.TryParseHex(value, out var color) ? color.ToHex() : _defaultAccent; }
    public int AutoLockMinutes { get; set => field = AutoLockOptions.Contains(value) ? value : DefaultAutoLockMinutes; } = DefaultAutoLockMinutes;

    // Falls back to the old theme.json (Mode, Accent) when settings.json is missing. Invalid values become defaults.
    public void Load()
    {
        if (File.Exists(FilePath)) Read(FilePath, nameof(Theme));
        else Read(Path.Combine(_directory, "theme.json"), "Mode");
    }

    // A failed write is not an error: the choice still applies to this session and is written again on the next change.
    public void Save()
    {
        var temporary = FilePath + ".tmp";
        try
        {
            Directory.CreateDirectory(_directory);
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
        (Theme, Accent, AutoLockMinutes) = (ThemeChoice.System, _defaultAccent, DefaultAutoLockMinutes);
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
}
