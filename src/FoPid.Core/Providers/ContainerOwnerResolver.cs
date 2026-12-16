using FoPid.Core.Model;
using FoPid.Core.Platform;

namespace FoPid.Core.Providers;

public sealed class ContainerOwnerResolver(IProcessRunner runner) : IContainerOwnerResolver
{
    private readonly ContainerCli _cli = new(runner, TimeSpan.FromSeconds(3));
    private static readonly string[] WslOwners = ["wslrelay", "wslhost", "vmmem", "vmmemWSL"];

    public async Task<IReadOnlyList<OwnerHint>> ResolveAsync(
        int port, PortProtocol protocol, IReadOnlyList<string> ownerProcessNames, CancellationToken ct)
    {
        var hints = new List<OwnerHint>();

        var docker = await _cli.LocalDockerPsAsync("ps --format \"{{.ID}}|{{.Names}}|{{.Image}}|{{.Ports}}\"", ct);
        if (docker.Status == ContainerStatus.Ready)
            hints.AddRange(ParseDockerPs(docker.Output, port, protocol));

        if (ownerProcessNames.Any(n => WslOwners.Contains(
                Path.GetFileNameWithoutExtension(n), StringComparer.OrdinalIgnoreCase)))
        {
            var wsl = await _cli.RunAsync("wsl.exe", "--list --quiet --running", ct);
            if (wsl.Status == ContainerStatus.Ready)
            {
                var distros = ParseWslList(wsl.Output);
                hints.AddRange(distros.Select(d => new OwnerHint(OwnerKind.Wsl, d,
                    distros.Count == 1 ? "Only running WSL distro" : "Running WSL distro (port mapping unknown)")));
            }
        }

        return hints;
    }

    // wsl.exe writes UTF-16LE; read as UTF-8 it arrives with interleaved NULs (and maybe a BOM), so strip those.
    internal static IReadOnlyList<string> ParseWslList(string raw) =>
        raw.Replace("\0", "").Replace(((char)0xFEFF).ToString(), "").Replace(((char)0xFFFD).ToString(), "")
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(n => !n.StartsWith("docker-desktop", StringComparison.OrdinalIgnoreCase))
            .ToList();

    internal static IReadOnlyList<OwnerHint> ParseDockerPs(string output, int port, PortProtocol protocol)
    {
        var hints = new List<OwnerHint>();

        foreach (var line in output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var f = line.Split('|', 4);
            if (f.Length < 4) continue;

            foreach (var mapping in f[3].Split(',', StringSplitOptions.TrimEntries))
            {
                if (ContainerPorts.ParseBinding(mapping) is { } binding && binding.Protocol == protocol
                    && port >= binding.Start && port <= binding.End)
                {
                    hints.Add(new OwnerHint(OwnerKind.Docker, f[1], $"{f[2]} ({f[0]}) {f[3]}"));
                    break;
                }
            }
        }

        return hints;
    }
}
