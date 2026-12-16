using System.ComponentModel;
using System.Text.RegularExpressions;
using FoPid.Core.Diagnostics;
using FoPid.Core.Platform;

namespace FoPid.Core.Providers;

public sealed class ContainerPortReader(IProcessRunner runner, ISocketTableProvider sockets, IProcessInspector processes)
{
    private readonly ContainerCli _cli = new(runner, TimeSpan.FromSeconds(5));
    private const string DockerFormat =
        """
        ps --format "{{.ID}}|{{.Names}}|{{.Image}}|{{.Ports}}|{{.Label \"com.docker.compose.service\"}}|{{.Label \"com.docker.compose.project\"}}"
        """;

    public async Task<ContainerSnapshot> ReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var docker = ReadDockerAsync(ct);
        var wsl = ReadWslAsync(ct);
        await Task.WhenAll(docker, wsl).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return new(await docker, await wsl);
    }

    private async Task<ContainerSource> ReadDockerAsync(CancellationToken ct)
    {
        var result = await _cli.LocalDockerPsAsync(DockerFormat, ct);
        return result.Status == ContainerStatus.Ready
            ? ContainerPorts.Docker(result.Output) : new(result.Status, [], []);
    }

    private async Task<ContainerSource> ReadWslAsync(CancellationToken ct)
    {
        var list = await _cli.RunAsync("wsl.exe", "--list --quiet --running", ct);
        if (list.Status != ContainerStatus.Ready)
            return new(list.Status, [], []);

        var distros = ContainerOwnerResolver.ParseWslList(list.Output).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var readings = await Task.WhenAll(distros.Select(async name =>
        {
            // No shell, sudo or user-supplied command. Reject names that can escape the quoted argument.
            if (name.StartsWith('-') || name.Contains('"') || name.Contains('\\') || name.Any(char.IsControl))
                return (Name: name, Status: ContainerStatus.Unavailable, Output: "");
            var result = await _cli.RunAsync("wsl.exe", $"--distribution \"{name}\" --exec ss -H -lntup", ct);
            return (Name: name, result.Status, result.Output);
        })).ConfigureAwait(false);

        var failed = readings.Where(r => r.Status != ContainerStatus.Ready).Select(r => r.Name).ToArray();
        var rows = ContainerPorts.CombineAddresses(readings.Where(r => r.Status == ContainerStatus.Ready)
            .SelectMany(r => ContainerPorts.Linux(r.Name, r.Output)));
        var status = failed.Length == 0 ? ContainerStatus.Ready : ContainerStatus.Partial;
        if (rows.Length == 0)
            return new(status, distros, rows, failed);

        ct.ThrowIfCancellationRequested();
        try
        {
            // Equal port numbers alone do not link a Linux socket to a Windows listener.
            var ports = rows.Select(r => (r.GuestPort, r.Protocol)).ToHashSet();
            var listeners = sockets.GetAll().Where(s => s.ProcessId > 0 && ports.Contains((s.LocalPort, s.Protocol))
                && PortDiagnosticEngine.IsListener(s, s.Protocol)).ToArray();
            var relays = processes.GetMany(listeners.Select(s => s.ProcessId).Distinct())
                .Where(p => Path.GetFileNameWithoutExtension(p.Name).ToLowerInvariant() is "wslrelay" or "wslhost")
                .Select(p => p.ProcessId).ToHashSet();
            var byPort = listeners.Where(s => relays.Contains(s.ProcessId)).ToLookup(s => (s.LocalPort, s.Protocol));
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (byPort[(row.GuestPort, row.Protocol)].FirstOrDefault() is { } relay)
                    rows[i] = row with { WindowsPort = relay.LocalPort, RelayPid = relay.ProcessId };
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The Linux listeners are still useful even when Windows socket inspection is unavailable.
            status = ContainerStatus.Partial;
        }
        return new(status, distros, rows, failed);
    }
}

internal sealed class ContainerCli(IProcessRunner runner, TimeSpan timeout)
{
    public async Task<(ContainerStatus Status, string Output)> LocalDockerPsAsync(string command, CancellationToken ct)
    {
        var context = await RunAsync("docker.exe", "context inspect --format \"{{.Endpoints.docker.Host}}\"", ct);
        if (context.Status != ContainerStatus.Ready)
            return context;

        // Pin ps to this local pipe. A remote Docker context publishes on a different machine.
        var endpoint = context.Output.Trim();
        if (!Regex.IsMatch(endpoint, @"^npipe:/+\./pipe/[a-zA-Z0-9._-]+$", RegexOptions.IgnoreCase))
            return (ContainerStatus.Remote, "");

        return await RunAsync("docker.exe", $"--host {endpoint} {command}", ct);
    }

    public async Task<(ContainerStatus Status, string Output)> RunAsync(string file, string args, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            var result = await runner.RunAsync(file, args, timeout, false, ct).ConfigureAwait(false);
            if (result.TimedOut)
                return (ContainerStatus.TimedOut, "");
            return result.ExitCode == 0 ? (ContainerStatus.Ready, result.StandardOutput) : (ContainerStatus.Unavailable, "");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode is 2 or 3)
        {
            return (ContainerStatus.Missing, "");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (ContainerStatus.Unavailable, "");
        }
    }
}
