using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FoPid.Core.Model;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace FoPid.App.Services;

public static partial class ProjectImporter
{
    private const int MaxFileBytes = 1024 * 1024;

    public static (ProjectProfile Profile, int Skipped) Scan(string folder, CancellationToken ct = default)
    {
        var root = new DirectoryInfo(folder);
        var pending = new Stack<DirectoryInfo>();
        pending.Push(root);
        var bindings = new Dictionary<(int Port, PortProtocol Protocol), SortedSet<string>>();
        var skipped = 0;

        void Add(int port, PortProtocol protocol, string service)
        {
            var key = (port, protocol);
            if (!bindings.TryGetValue(key, out var names))
                bindings[key] = names = new(StringComparer.OrdinalIgnoreCase);
            names.Add(service);
        }

        while (pending.TryPop(out var dir))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                foreach (var entry in dir.EnumerateFileSystemInfos())
                {
                    ct.ThrowIfCancellationRequested();
                    if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                        continue;
                    var name = entry.Name.ToLowerInvariant();
                    if (entry is DirectoryInfo sub)
                    {
                        if (name is not (".git" or ".vs" or ".idea" or "bin" or "obj" or "node_modules" or "artifacts"))
                            pending.Push(sub);
                        continue;
                    }

                    var launch = name == "launchsettings.json";
                    var compose = ComposeFile().IsMatch(name);
                    if (!launch && !compose && !(name.StartsWith("appsettings.", StringComparison.Ordinal)
                        && name.EndsWith(".json", StringComparison.Ordinal)))
                        continue;

                    try
                    {
                        using var stream = File.OpenRead(entry.FullName);
                        if (stream.Length > MaxFileBytes)
                        {
                            skipped++;
                            continue;
                        }
                        using var reader = new StreamReader(stream);
                        if (compose)
                            ReadCompose(reader, Add);
                        else
                        {
                            var service = launch && dir.Name.Equals("Properties", StringComparison.OrdinalIgnoreCase)
                                ? dir.Parent?.Name ?? dir.Name : dir.Name;
                            foreach (var port in ReadDotnet(reader.ReadToEnd(), launch))
                                Add(port, PortProtocol.Tcp, service);
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or YamlException or ArgumentException)
                    {
                        skipped++;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                skipped++;
            }
        }

        var profile = new ProjectProfile
        {
            Name = root.Name,
            Ports = bindings.OrderBy(b => b.Key.Port).ThenBy(b => b.Key.Protocol)
                .Select(b => new ProfilePort
                {
                    Port = b.Key.Port, Protocol = b.Key.Protocol, ServiceName = string.Join(", ", b.Value)
                }).ToList()
        };
        return (profile, skipped);
    }

    private static HashSet<int> ReadDotnet(string json, bool launch)
    {
        var root = JsonNode.Parse(json, new JsonNodeOptions { PropertyNameCaseInsensitive = true },
            new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }) as JsonObject;
        var ports = new HashSet<int>();
        if (root is null)
            return ports;

        void ReadValues(JsonNode? value, bool urls = false)
        {
            if (value is not JsonValue scalar)
                return;
            foreach (var item in scalar.ToString().Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var number = urls ? BindingUrl().Match(item).Groups[1].Value : item;
                if (TryPort(number, out var port))
                    ports.Add(port);
            }
        }

        void ReadBindings(JsonObject settings)
        {
            foreach (var prefix in new[] { "", "ASPNETCORE_", "DOTNET_" })
            {
                ReadValues(settings[prefix + "URLS"], urls: true);
                ReadValues(settings[prefix + "HTTP_PORTS"]);
                ReadValues(settings[prefix + "HTTPS_PORTS"]);
            }
        }

        if (launch)
        {
            if (root["profiles"] is JsonObject profiles)
                foreach (var (_, node) in profiles)
                    if (node is JsonObject profile)
                    {
                        // Container environment variables describe internal ports, not host mappings.
                        if (profile["commandName"]?.ToString() is "Docker" or "DockerCompose" or "Container")
                        {
                            ReadValues(profile["httpPort"]);
                            ReadValues(profile["sslPort"]);
                            continue;
                        }
                        ReadValues(profile["applicationUrl"], urls: true);
                        if (profile["environmentVariables"] is JsonObject variables)
                            ReadBindings(variables);
                    }
            if (root["iisSettings"] is JsonObject iis && iis["iisExpress"] is JsonObject express)
            {
                ReadValues(express["applicationUrl"], urls: true);
                ReadValues(express["sslPort"]);
            }
        }
        else
        {
            ReadBindings(root);
            if (root["Kestrel"] is JsonObject kestrel && kestrel["Endpoints"] is JsonObject endpoints)
                foreach (var (_, node) in endpoints)
                    if (node is JsonObject endpoint)
                        ReadValues(endpoint["Url"], urls: true);
        }
        return ports;
    }

    private static void ReadCompose(TextReader reader, Action<int, PortProtocol, string> add)
    {
        var yaml = new YamlStream();
        yaml.Load(new ComposeParser(reader));
        foreach (var document in yaml.Documents)
        {
            if (Child(document.RootNode, "services") is not YamlMappingNode services)
                continue;
            foreach (var (key, service) in services.Children)
            {
                if (key is not YamlScalarNode { Value: { Length: > 0 } name } || !ServiceName().IsMatch(name) ||
                    Child(service, "ports") is not YamlSequenceNode ports)
                    continue;
                foreach (var mapping in ports.Children)
                {
                    string? published, target, protocol;
                    if (mapping is YamlScalarNode { Value: { } shortForm })
                    {
                        var match = PortMapping().Match(shortForm);
                        if (!match.Success)
                            continue;
                        published = match.Groups[1].Value;
                        target = match.Groups[2].Value;
                        protocol = match.Groups[3].Value;
                    }
                    else
                    {
                        published = (Child(mapping, "published") as YamlScalarNode)?.Value;
                        target = (Child(mapping, "target") as YamlScalarNode)?.Value;
                        protocol = (Child(mapping, "protocol") as YamlScalarNode)?.Value;
                    }
                    var transport = protocol?.ToLowerInvariant();
                    if ((transport is null or "" or "tcp" or "udp") &&
                        TryPort(published, out var port) && TryPort(target, out _))
                        add(port, transport == "udp" ? PortProtocol.Udp : PortProtocol.Tcp, name);
                }
            }
        }

        static YamlNode? Child(YamlNode node, string key) =>
            node is YamlMappingNode map && map.Children.TryGetValue(key, out var value) ? value : null;
    }

    // Limit nesting before the YAML representation model recursively constructs nodes.
    private sealed class ComposeParser(TextReader reader) : IParser
    {
        private readonly Parser _parser = new(reader);
        private int _depth;
        public ParsingEvent? Current => _parser.Current;

        public bool MoveNext()
        {
            if (!_parser.MoveNext())
                return false;
            _depth += Current!.NestingIncrease;
            if (_depth > 64)
                throw new YamlException("Compose file exceeds the nesting limit.");
            return true;
        }
    }

    private static bool TryPort(string? text, out int port) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is > 0 and <= 65535;

    [GeneratedRegex(@"^(?:docker-)?compose(?:[.-].+)?\.ya?ml$")]
    private static partial Regex ComposeFile();

    [GeneratedRegex(@"^[a-zA-Z0-9._-]+$")]
    private static partial Regex ServiceName();

    [GeneratedRegex(@"^https?://(?:\[[0-9a-f:]+\]|[\w.*+-]+):([0-9]+)(?:/.*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BindingUrl();

    [GeneratedRegex(@"^(?:(?:\[[0-9a-f:]+\]|[0-9.]+):)?([0-9]+):([0-9]+)(?:/(tcp|udp))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PortMapping();
}
