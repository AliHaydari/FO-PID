using FoPid.Core.Model;
using FoPid.Core.Platform;

namespace FoPid.Core.Providers;

public sealed class ContainerOwnerResolver : IContainerOwnerResolver
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);
    private static readonly string[] WslOwners = ["wslrelay", "wslhost", "vmmem", "vmmemWSL"];

    private readonly IProcessRunner _runner;

    public ContainerOwnerResolver(IProcessRunner runner) => _runner = runner;

    public async Task<IReadOnlyList<OwnerHint>> ResolveAsync(
        int port, PortProtocol protocol, IReadOnlyList<string> ownerProcessNames, CancellationToken ct)
    {
        var hints = new List<OwnerHint>();

        if (IsOnPath("docker.exe"))
        {
            try
            {
                var r = await _runner.RunAsync(
                    "docker", "ps --format \"{{.ID}}|{{.Names}}|{{.Image}}|{{.Ports}}\"", Timeout, false, ct);
                if (r.ExitCode == 0 && !r.TimedOut)
                    hints.AddRange(ParseDockerPs(r.StandardOutput, port, protocol));
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { }
        }

        if (ownerProcessNames.Any(n => WslOwners.Contains(
                Path.GetFileNameWithoutExtension(n), StringComparer.OrdinalIgnoreCase)))
        {
            try
            {
                var r = await _runner.RunAsync("wsl.exe", "-l -q --running", Timeout, false, ct);
                if (r.ExitCode == 0 && !r.TimedOut)
                {
                    var distros = ParseWslList(r.StandardOutput);
                    hints.AddRange(distros.Select(d => new OwnerHint(OwnerKind.Wsl, d,
                        distros.Count == 1 ? "Only running WSL distro" : "Running WSL distro (port mapping unknown)")));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { }
        }

        return hints;
    }

    private static bool IsOnPath(string file) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Any(d => { try { return File.Exists(Path.Combine(d.Trim('"'), file)); } catch { return false; } });

    // wsl.exe writes UTF-16LE; read as UTF-8 it arrives with interleaved NULs (and maybe a BOM), so strip those.
    internal static IReadOnlyList<string> ParseWslList(string raw) =>
        raw.Replace("\0", "").Replace(((char)0xFEFF).ToString(), "").Replace(((char)0xFFFD).ToString(), "")
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(n => !n.StartsWith("docker-desktop", StringComparison.OrdinalIgnoreCase))
            .ToList();

    internal static IReadOnlyList<OwnerHint> ParseDockerPs(string output, int port, PortProtocol protocol)
    {
        var hints = new List<OwnerHint>();
        var proto = protocol == PortProtocol.Tcp ? "tcp" : "udp";

        foreach (var line in output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var f = line.Split('|', 4);
            if (f.Length < 4) continue;

            foreach (var mapping in f[3].Split(',', StringSplitOptions.TrimEntries))
            {
                var arrow = mapping.IndexOf("->", StringComparison.Ordinal);
                var slash = mapping.LastIndexOf('/');
                if (arrow < 0 || slash < arrow || !mapping[(slash + 1)..].Equals(proto, StringComparison.OrdinalIgnoreCase))
                    continue;

                var hostSpec = mapping[(mapping.LastIndexOf(':', arrow) + 1)..arrow];
                var dash = hostSpec.IndexOf('-');
                var lo = hostSpec; var hi = hostSpec;
                if (dash > 0) { lo = hostSpec[..dash]; hi = hostSpec[(dash + 1)..]; }

                if (int.TryParse(lo, out var l) && int.TryParse(hi, out var h) && port >= l && port <= h)
                {
                    hints.Add(new OwnerHint(OwnerKind.Docker, f[1], $"{f[2]} ({f[0]}) {f[3]}"));
                    break;
                }
            }
        }

        return hints;
    }
}
