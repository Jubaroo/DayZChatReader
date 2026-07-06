using System.IO;
using System.Text.Json;

namespace DayZChatReader.Config;

public static class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static string AppDataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DayZChatReader");

    public static string ConfigPath => Path.Combine(AppDataDir, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return new AppConfig();
            using var fs = File.OpenRead(ConfigPath);
            return JsonSerializer.Deserialize<AppConfig>(fs, JsonOptions) ?? new AppConfig();
        }
        catch
        {
            return new AppConfig();
        }
    }

    public static void Save(AppConfig config)
    {
        Directory.CreateDirectory(AppDataDir);
        using var fs = File.Create(ConfigPath);
        JsonSerializer.Serialize(fs, config, JsonOptions);
    }
}
