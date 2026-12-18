using System.Text.Json;

namespace SimpleFPSCounter;

internal sealed class Settings
{
    public int SettingsVersion { get; set; }
    public string PresentMonPath { get; set; } = "";
    public bool Fps { get; set; } = true;
    public bool MinMax { get; set; }
    public bool Low { get; set; }
    public bool FrameTime { get; set; }
    public bool Graph { get; set; }
    public bool FrameTypes { get; set; }
    public bool Cpu { get; set; }
    public bool Gpu { get; set; }
    public bool Ram { get; set; }
    public bool Vram { get; set; }
    public int? X { get; set; }
    public int? Y { get; set; }

    private static string PathName => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SimpleFPSCounter", "settings.json");

    public static Settings Load()
    {
        if (!File.Exists(PathName)) return new Settings { SettingsVersion = 2 };
        Settings settings;
        try
        {
            settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathName))
                ?? throw new JsonException("O arquivo não contém configurações válidas.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            MessageBox.Show($"Não foi possível ler as configurações: {ex.Message}\nOs padrões serão usados.",
                "Simple FPS Counter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return new Settings { SettingsVersion = 2 };
        }
        try
        {
            if (settings.Migrate())
                settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Não foi possível atualizar as configurações: {ex.Message}",
                "Simple FPS Counter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        return settings;
    }

    internal bool Migrate()
    {
        if (SettingsVersion >= 2) return false;
        if (SettingsVersion == 0 && Fps && MinMax && Low && FrameTime && Graph && FrameTypes && Cpu && Gpu && Ram && Vram)
            MinMax = Low = FrameTime = Graph = FrameTypes = Cpu = Gpu = Ram = Vram = false;
        if (string.Equals(Path.GetFileName(PresentMonPath), BundledPresentMon.FileName, StringComparison.OrdinalIgnoreCase) &&
            (!File.Exists(PresentMonPath) || BundledPresentMon.HasExpectedHash(PresentMonPath)))
            PresentMonPath = "";
        SettingsVersion = 2;
        return true;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        File.WriteAllText(PathName, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
