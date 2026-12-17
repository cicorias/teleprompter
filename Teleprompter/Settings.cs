using System.Text.Json;

namespace Teleprompter;

public sealed class Settings
{
    public string Markdown { get; set; } = string.Empty;
    public double Speed { get; set; } = 40;        // pixels per second
    public double FontSize { get; set; } = 36;
    public double Opacity { get; set; } = 92;      // percent
    public bool HideFromCapture { get; set; } = true;
    public int? X { get; set; }
    public int? Y { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }

    // TELEPROMPTER_SETTINGS_DIR overrides the folder (used by tools\store-screenshots.ps1 so
    // screenshots never touch your real script). In the Store build, Windows redirects
    // %LOCALAPPDATA% into the package's private data folder.
    private static readonly string Dir =
        Environment.GetEnvironmentVariable("TELEPROMPTER_SETTINGS_DIR") is { Length: > 0 } dir
            ? dir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Teleprompter");
    private static readonly string FilePath = Path.Combine(Dir, "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch { /* corrupt file: start fresh */ }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* best effort */ }
    }
}
