using System.Globalization;
using System.Text.RegularExpressions;
using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public sealed record ContainerPort(OwnerKind Kind, string Name, PortProtocol Protocol,
    int GuestPort, int? WindowsPort, string Address, string? Service = null, string? Project = null,
    string? Image = null, string? ContainerId = null, int? LinuxPid = null, int? RelayPid = null);

public enum ContainerStatus { Ready, Missing, Unavailable, TimedOut, Remote, Partial }

public sealed record ContainerSource(ContainerStatus Status, string[] Instances, ContainerPort[] Ports,
    string[]? FailedInstances = null);

public sealed record ContainerSnapshot(ContainerSource Docker, ContainerSource Wsl);

internal static partial class ContainerPorts
{
    internal static ContainerSource Docker(string output)
    {
        var rows = new List<ContainerPort>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var partial = false;
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.TrimEnd('\r').Split('|');
            if (fields.Length != 6 || fields[0].Length == 0 || fields[1].Length == 0)
            {
                partial = true;
                continue;
            }

            var name = fields[1];
            names.Add(name);
            foreach (var binding in fields[3].Split(',', StringSplitOptions.TrimEntries))
            {
                // A bare "80/tcp" is exposed in the image but has no published Windows port.
                if (!binding.Contains("->", StringComparison.Ordinal))
                    continue;
                if (ParseBinding(binding) is not { } map)
                {
                    partial = true;
                    continue;
                }

                for (int port = map.Start; port <= map.End; port++)
                    rows.Add(new(OwnerKind.Docker, name, map.Protocol, map.Target + port - map.Start,
                        port, map.Address, EmptyToNull(fields[4]), EmptyToNull(fields[5]), fields[2], fields[0]));
            }
        }

        return new(partial ? ContainerStatus.Partial : ContainerStatus.Ready, names.ToArray(), CombineAddresses(rows));
    }

    private static string? EmptyToNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    internal static (string Address, int Start, int End, int Target, PortProtocol Protocol)? ParseBinding(string value)
    {
        var arrow = value.IndexOf("->", StringComparison.Ordinal);
        var slash = value.LastIndexOf('/');
        if (arrow <= 0 || slash <= arrow + 2 || Protocol(value[(slash + 1)..]) is not { } protocol)
            return null;

        var colon = value.LastIndexOf(':', arrow);
        if (!TryRange(value[(colon + 1)..arrow], out var first, out var last)
            || !TryRange(value[(arrow + 2)..slash], out var target, out var end)
            || last - first != end - target)
            return null;
        return (colon < 1 ? "*" : value[..colon], first, last, target, protocol);
    }

    private static bool TryRange(string value, out int first, out int last)
    {
        var parts = value.Split('-', 2);
        last = 0;
        if (!TryPort(parts[0], out first))
            return false;
        last = first;
        return parts.Length == 1 || (TryPort(parts[1], out last) && last >= first);
    }

    private static bool TryPort(string text, out int port) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is >= 1 and <= 65535;

    private static PortProtocol? Protocol(string name) => name.ToLowerInvariant() switch
    {
        "tcp" => PortProtocol.Tcp,
        "udp" => PortProtocol.Udp,
        _ => null
    };

    // ss -H -lntup lists the local endpoint before the peer. Process details can be hidden.
    internal static IEnumerable<ContainerPort> Linux(string distro, string output)
    {
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.Split((char[]?)null, 7, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 6 || Protocol(fields[0]) is not { } protocol ||
                fields[1] != (protocol == PortProtocol.Tcp ? "LISTEN" : "UNCONN"))
                continue;

            var colon = fields[4].LastIndexOf(':');
            if (colon < 1 || !TryPort(fields[4][(colon + 1)..], out var port))
                continue;

            var row = new ContainerPort(OwnerKind.Wsl, distro, protocol, port, null, fields[4][..colon]);
            var matches = ProcessPattern().Matches(fields.Length == 7 ? fields[6] : "");
            if (matches.Count == 0)
                yield return row;
            foreach (Match match in matches)
                yield return row with
                {
                    Service = match.Groups[1].Value,
                    LinuxPid = int.TryParse(match.Groups[2].Value, out var pid) && pid > 0 ? pid : null
                };
        }
    }

    [GeneratedRegex("\\(\"([^\"]+)\",pid=([0-9]+)")]
    private static partial Regex ProcessPattern();

    internal static ContainerPort[] CombineAddresses(IEnumerable<ContainerPort> rows) =>
        rows.GroupBy(row => row with { Address = "" })
            .Select(g => g.Key with { Address = string.Join(" · ", g.Select(row => row.Address).Distinct()) })
            .OrderBy(row => row.WindowsPort ?? row.GuestPort)
            .ThenBy(row => row.Protocol)
            .ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
}
