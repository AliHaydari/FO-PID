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
    bool LoadFailed { get; }

    List<ProjectProfile> Load();

    void Save(IEnumerable<ProjectProfile> profiles);
}

public sealed class ProfilesStore : IProfilesStore
{
    private readonly PortListFile<ProjectProfile> _file;

    public ProfilesStore() : this(Path.Combine(AppDataPaths.RootDirectory, "profiles.json")) { }

    public ProfilesStore(string filePath) => _file = new(filePath, FoPidJsonContext.Default.ListProjectProfile);

    public bool LoadFailed => _file.LoadFailed;

    public List<ProjectProfile> Load() =>
        _file.Load(p => p.Ports is not null && p.Ports.All(port => port is not null)) ?? [];

    public void Save(IEnumerable<ProjectProfile> profiles) => _file.Save(profiles.ToList());
}
