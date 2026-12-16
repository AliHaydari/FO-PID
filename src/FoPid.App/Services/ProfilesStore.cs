using System.Text.Json;
using FoPid.Core.Model;

namespace FoPid.App.Services;

public enum PortExpectation { ReportOnly, Listening, Free }

public sealed record ProfilePort
{
    public int Port { get; set; }

    public PortProtocol Protocol { get; set; } = PortProtocol.Tcp;

    public string ServiceName { get; set; } = string.Empty;

    public string ExpectedProcess { get; set; } = string.Empty;

    public string HttpHealthPath { get; set; } = string.Empty;

    public bool HttpHealthUseHttps { get; set; }

    public PortExpectation Expectation { get; set; }

    public override string ToString() => $"{Port}/{(Protocol == PortProtocol.Udp ? "UDP" : "TCP")}";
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
    private readonly string _filePath;

    public ProfilesStore() : this(Path.Combine(AppDataPaths.RootDirectory, "profiles.json")) { }

    public ProfilesStore(string filePath) => _filePath = filePath;

    public List<ProjectProfile> Load()
    {
        try
        {
            return File.Exists(_filePath)
                ? JsonSerializer.Deserialize(File.ReadAllText(_filePath), FoPidJsonContext.Default.ListProjectProfile) ?? []
                : [];
        }
        catch
        {
            return [];
        }
    }

    public void Save(IEnumerable<ProjectProfile> profiles)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        var tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(profiles.ToList(), FoPidJsonContext.Default.ListProjectProfile));
        try
        {
            File.Move(tempPath, _filePath, overwrite: true);
        }
        catch
        {
            File.Delete(tempPath);
            throw;
        }
    }
}
