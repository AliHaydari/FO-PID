using System.Text.Json;

namespace FoPid.App.Services;

public sealed class JsonSettingsStore : ISettingsStore
{
    private readonly string _filePath;

    public JsonSettingsStore()
        : this(AppDataPaths.SettingsFilePath)
    {
    }

    public JsonSettingsStore(string filePath) => _filePath = filePath;

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath))
                return new AppSettings();

            var json = File.ReadAllText(_filePath);
            var settings = JsonSerializer.Deserialize(json, FoPidJsonContext.Default.AppSettings);
            return settings ?? new AppSettings();
        }
        catch
        {
            TryDeleteCorruptFile();
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            var directory = Path.GetDirectoryName(_filePath)!;
            Directory.CreateDirectory(directory);

            var tempPath = _filePath + ".tmp";
            var json = JsonSerializer.Serialize(settings, FoPidJsonContext.Default.AppSettings);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _filePath, overwrite: true);
        }
        catch
        {
            // Never crash the app because of settings persistence.
        }
    }

    private void TryDeleteCorruptFile()
    {
        try
        {
            if (File.Exists(_filePath))
                File.Delete(_filePath);
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
