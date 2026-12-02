using System.Text.Json;
using FoPid.Core.Model;

namespace FoPid.App.Services;

public sealed class ProfilePort
{
    public int Port { get; set; }

    public PortProtocol Protocol { get; set; } = PortProtocol.Tcp;
}

public sealed class ProjectProfile
{
    public string Name { get; set; } = string.Empty;

    public List<ProfilePort> Ports { get; set; } = [];

    public string PortsText =>
        string.Join(", ", Ports.Select(p => p.Protocol == PortProtocol.Udp ? $"{p.Port}/udp" : p.Port.ToString()));
}

public interface IProfilesStore
{
    List<ProjectProfile> Load();

    void Save(IEnumerable<ProjectProfile> profiles);
}

public sealed class ProfilesStore : IProfilesStore
{
    private static string FilePath => Path.Combine(AppDataPaths.RootDirectory, "profiles.json");

    public List<ProjectProfile> Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize(File.ReadAllText(FilePath), FoPidJsonContext.Default.ListProjectProfile) ?? []
                : [];
        }
        catch
        {
            return [];
        }
    }

    public void Save(IEnumerable<ProjectProfile> profiles)
    {
        try
        {
            Directory.CreateDirectory(AppDataPaths.RootDirectory);
            var tempPath = FilePath + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(profiles.ToList(), FoPidJsonContext.Default.ListProjectProfile));
            File.Move(tempPath, FilePath, overwrite: true);
        }
        catch
        {
            // Never crash the app because of profile persistence.
        }
    }
}
