using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace FoPid.App.Services;

internal sealed class PortListFile<T>(string path, JsonTypeInfo<List<T>> type) where T : class
{
    public bool LoadFailed { get; private set; }

    public List<T>? Load(Func<T, bool>? valid = null)
    {
        try
        {
            var items = JsonSerializer.Deserialize(File.ReadAllText(path), type);
            if (items is null || items.Any(item => item is null || valid?.Invoke(item) == false))
                throw new JsonException();
            LoadFailed = false;
            return items;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            LoadFailed = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            LoadFailed = true;
        }
        return null;
    }

    public void Save(List<T> items)
    {
        // A temporary read error may have cleared by now, but the in-memory list is still incomplete.
        if (LoadFailed)
            throw new IOException("Cannot replace a list that could not be loaded.");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tempPath = path + ".tmp";
        try
        {
            File.WriteAllText(tempPath, JsonSerializer.Serialize(items, type));
            File.Move(tempPath, path, overwrite: true);
        }
        catch
        {
            File.Delete(tempPath);
            throw;
        }
    }
}
