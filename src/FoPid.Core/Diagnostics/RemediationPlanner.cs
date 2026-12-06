using FoPid.Core.Model;
using FoPid.Core.Providers;
using FoPid.Core.Remediation;

namespace FoPid.Core.Diagnostics;

public sealed class RemediationPlanner
{
    public IReadOnlyList<RemediationOption> Plan(PortDiagnosis diagnosis)
    {
        var options = new List<RemediationOption>();

        switch (diagnosis.Verdict)
        {
            case PortVerdict.OccupiedByProcess:
                AddProcessRemediations(options, diagnosis);
                if (diagnosis.Firewall?.Status == FirewallStatus.NoRuleDefaultBlock)
                {
                    var exposed = diagnosis.SocketOwners
                        .Where(r => PortDiagnosticEngine.IsListener(r, diagnosis.Protocol)
                            && !PortDiagnosticEngine.IsLoopbackBound(r))
                        .ToList();
                    if (exposed.Count > 0)
                    {
                        // Scope to the program only when every exposed listener is the same known executable.
                        var paths = exposed
                            .Select(r => diagnosis.Processes.FirstOrDefault(p => p.ProcessId == r.ProcessId)?.ExecutablePath)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList();
                        var program = paths is [{ Length: > 0 } only] ? only : null;
                        var profiles = diagnosis.Firewall.ActiveProfiles
                            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(p => p.ToLowerInvariant());
                        options.Add(CreateAddFirewallRule(
                            diagnosis.Port, diagnosis.Protocol, program, string.Join(',', profiles)));
                    }
                }
                break;

            case PortVerdict.OccupiedByHttpSys:
                AddProcessRemediations(options, diagnosis);
                break;

            case PortVerdict.OccupiedByPortProxy:
                AddPortProxyRemediations(options, diagnosis);
                break;

            case PortVerdict.BlockedByExclusion:
                AddExclusionRemediations(options, diagnosis);
                break;

            case PortVerdict.BlockedByReservation:
                break; // needs the registry ranges, which the engine adds (CreateRemoveReservedPort)

            case PortVerdict.BlockedPrivileged:
                if (!diagnosis.WasElevated)
                    options.Add(CreateRelaunchElevated());
                options.Add(CreateRestartWinnat());
                break;

            case PortVerdict.Free:
                break;

            case PortVerdict.Indeterminate:
                break;
        }

        foreach (var urlAcl in diagnosis.MatchingUrlAcls)
            options.Add(CreateDeleteUrlAcl(urlAcl));

        return options;
    }

    /// <summary>For a plain process owner only processes holding a listener are targets; clients sharing the port number are not.</summary>
    public static bool IsKillTarget(PortDiagnosis diagnosis, int processId) =>
        diagnosis.Verdict != PortVerdict.OccupiedByProcess
        || diagnosis.SocketOwners.Any(r => r.ProcessId == processId && PortDiagnosticEngine.IsListener(r, diagnosis.Protocol));

    private static void AddProcessRemediations(List<RemediationOption> options, PortDiagnosis diagnosis)
    {
        foreach (var proc in diagnosis.Processes)
        {
            if (!IsKillTarget(diagnosis, proc.ProcessId))
                continue;

            var stoppable = proc.Services.Where(s => s.CanStop).ToList();
            foreach (var svc in stoppable)
                options.Add(CreateStopService(svc));

            if (ProtectedProcesses.IsHardBlocked(proc.ProcessId, proc.Name, out _))
                continue;

            options.Add(CreateKillProcess(proc, stoppable.Count > 0));
            options.Add(CreateKillProcessTree(proc));
        }
    }

    private static void AddPortProxyRemediations(List<RemediationOption> options, PortDiagnosis diagnosis)
    {
        foreach (var entry in diagnosis.MatchingPortProxies)
        {
            options.Add(new RemediationOption(
                "DELETE_PORTPROXY",
                "Remediation.DeletePortProxy.Title",
                "Remediation.DeletePortProxy.Description",
                $"{entry.ListenAddress}:{entry.ListenPort}",
                RequiresElevation: true,
                RequiresReboot: false,
                Risk: RemediationRisk.Low,
                "Remediation.DeletePortProxy.Confirm",
                [
                    $"netsh interface portproxy delete {entry.Kind} listenport={entry.ListenPort} listenaddress={entry.ListenAddress}"
                ]));
        }
    }

    private static void AddExclusionRemediations(List<RemediationOption> options, PortDiagnosis diagnosis)
    {
        var offeredRestart = false;
        foreach (var exclusion in diagnosis.MatchingExclusions)
        {
            if (exclusion.IsAdministered)
            {
                var protocol = exclusion.Protocol == PortProtocol.Tcp ? "tcp" : "udp";
                var ipv = exclusion.IsIPv6 ? "ipv6" : "ipv4";
                options.Add(new RemediationOption(
                    "DELETE_EXCLUSION",
                    "Remediation.DeleteExclusion.Title",
                    "Remediation.DeleteExclusion.Description",
                    $"{exclusion.StartPort}-{exclusion.EndPort}",
                    RequiresElevation: true,
                    RequiresReboot: false,
                    Risk: RemediationRisk.Medium,
                    "Remediation.DeleteExclusion.Confirm",
                    [
                        $"netsh int {ipv} delete excludedportrange protocol={protocol} startport={exclusion.StartPort} numberofports={exclusion.Count}"
                    ]));
            }
            else if (!offeredRestart)
            {
                options.Add(CreateRestartWinnat());
                offeredRestart = true;
            }
        }

        var families = diagnosis.MatchingExclusions.Select(e => e.IsIPv6).Distinct().ToList();
        options.Add(CreateReservePortPersistent(
            diagnosis.Port,
            diagnosis.Protocol,
            families.Count > 0 ? families : [false]));
    }

    private static RemediationOption CreateStopService(ServiceInfo svc) =>
        new(
            "STOP_SERVICE",
            "Remediation.StopService.Title",
            "Remediation.StopService.Description",
            svc.DisplayName,
            RequiresElevation: true,
            RequiresReboot: false,
            Risk: RemediationRisk.Medium,
            "Remediation.StopService.Confirm",
            [$"sc stop {svc.ServiceName}"]);

    private static RemediationOption CreateKillProcess(ProcessInfo proc, bool secondaryToService) =>
        new(
            "KILL_PROCESS",
            "Remediation.KillProcess.Title",
            "Remediation.KillProcess.Description",
            $"PID {proc.ProcessId} ({proc.Name})",
            RequiresElevation: proc.IsElevated == true,
            RequiresReboot: false,
            Risk: secondaryToService ? RemediationRisk.High : RemediationRisk.High,
            "Remediation.KillProcess.Confirm",
            [$"taskkill /PID {proc.ProcessId}"]);

    private static RemediationOption CreateKillProcessTree(ProcessInfo proc) =>
        new(
            "KILL_PROCESS_TREE",
            "Remediation.KillProcessTree.Title",
            "Remediation.KillProcessTree.Description",
            $"PID {proc.ProcessId} ({proc.Name})",
            RequiresElevation: proc.IsElevated == true,
            RequiresReboot: false,
            Risk: RemediationRisk.High,
            "Remediation.KillProcessTree.Confirm",
            [$"taskkill /PID {proc.ProcessId} /T"]);

    /// <summary>
    /// Removes <paramref name="port"/> from the raw ReservedPorts entries. Only "start-end" entries (trimmed) that
    /// contain the port are split; every other entry is kept verbatim and in order.
    /// </summary>
    public static IReadOnlyList<string> RemovePort(IReadOnlyList<string> entries, int port)
    {
        var result = new List<string>();
        foreach (var entry in entries)
        {
            if (!ReservedPortsProvider.TryParseRange(entry, out var start, out var end) || port < start || port > end)
            {
                result.Add(entry);
                continue;
            }

            if (start < port)
                result.Add($"{start}-{port - 1}");
            if (port < end)
                result.Add($"{port + 1}-{end}");
        }

        return result;
    }

    public static RemediationOption CreateRemoveReservedPort(int port, IReadOnlyList<(int Start, int End)> ranges)
    {
        const string key = @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters";
        var remaining = new List<string>();
        foreach (var (start, end) in ranges)
        {
            if (port < start || port > end)
                remaining.Add($"{start}-{end}");
            else
            {
                if (start < port)
                    remaining.Add($"{start}-{port - 1}");
                if (port < end)
                    remaining.Add($"{port + 1}-{end}");
            }
        }

        // reg.exe separates REG_MULTI_SZ entries with the literal two characters \0.
        var command = remaining.Count > 0
            ? $"reg add \"{key}\" /v ReservedPorts /t REG_MULTI_SZ /d \"{string.Join(@"\0", remaining)}\" /f"
            : $"reg delete \"{key}\" /v ReservedPorts /f";

        return new(
            "REMOVE_RESERVED_PORT",
            "Remediation.RemoveReservedPort.Title",
            "Remediation.RemoveReservedPort.Description",
            port.ToString(),
            RequiresElevation: true,
            RequiresReboot: true,
            Risk: RemediationRisk.Medium,
            "Remediation.RemoveReservedPort.Confirm",
            [command]);
    }

    public static RemediationOption CreateAddFirewallRule(
        int port, PortProtocol protocol, string? program = null, string? profile = null)
    {
        var proto = protocol == PortProtocol.Tcp ? "TCP" : "UDP";
        var scope = (string.IsNullOrEmpty(program) ? "" : $" program=\"{program}\"")
            + (string.IsNullOrEmpty(profile) ? "" : $" profile={profile}");
        return new(
            "ADD_FIREWALL_RULE",
            "Remediation.AddFirewallRule.Title",
            "Remediation.AddFirewallRule.Description",
            $"{proto} {port}",
            RequiresElevation: true,
            RequiresReboot: false,
            Risk: RemediationRisk.Medium,
            "Remediation.AddFirewallRule.Confirm",
            [$"netsh advfirewall firewall add rule name=\"FO-PID {proto} {port}\" dir=in action=allow protocol={proto} localport={port}{scope}"]);
    }

    public static RemediationOption CreateRestartWinnat() =>
        new(
            "RESTART_WINNAT",
            "Remediation.RestartWinnat.Title",
            "Remediation.RestartWinnat.Description",
            null,
            RequiresElevation: true,
            RequiresReboot: false,
            Risk: RemediationRisk.Medium,
            "Remediation.RestartWinnat.Confirm",
            ["net stop winnat", "net start winnat"]);

    public static RemediationOption CreateReservePortPersistent(
        int port,
        PortProtocol protocol,
        IEnumerable<bool> ipv6Families)
    {
        var proto = protocol == PortProtocol.Tcp ? "tcp" : "udp";
        var commands = new List<string> { "net stop winnat" };
        commands.AddRange(ipv6Families.Select(v6 =>
            $"netsh int {(v6 ? "ipv6" : "ipv4")} add excludedportrange protocol={proto} startport={port} numberofports=1 store=persistent"));
        commands.Add("net start winnat");

        return new(
            "RESERVE_PORT_PERSISTENT",
            "Remediation.ReservePortPersistent.Title",
            "Remediation.ReservePortPersistent.Description",
            port.ToString(),
            RequiresElevation: true,
            RequiresReboot: false,
            Risk: RemediationRisk.Medium,
            "Remediation.ReservePortPersistent.Confirm",
            commands);
    }

    private static RemediationOption CreateDeleteUrlAcl(UrlAclEntry entry) =>
        new(
            "DELETE_URLACL",
            "Remediation.DeleteUrlAcl.Title",
            "Remediation.DeleteUrlAcl.Description",
            entry.Url,
            RequiresElevation: true,
            RequiresReboot: false,
            Risk: RemediationRisk.Medium,
            "Remediation.DeleteUrlAcl.Confirm",
            [$"netsh http delete urlacl url={entry.Url}"]);

    public static RemediationOption CreateRelaunchElevated() =>
        new(
            "RELAUNCH_ELEVATED",
            "Remediation.RelaunchElevated.Title",
            "Remediation.RelaunchElevated.Description",
            null,
            RequiresElevation: false,
            RequiresReboot: false,
            Risk: RemediationRisk.Low,
            "Remediation.RelaunchElevated.Confirm",
            []);

    public static RemediationOption CreateFixDynamicPortRange() =>
        new(
            "FIX_DYNAMIC_PORT_RANGE",
            "Remediation.FixDynamicPortRange.Title",
            "Remediation.FixDynamicPortRange.Description",
            null,
            RequiresElevation: true,
            RequiresReboot: true,
            Risk: RemediationRisk.Medium,
            "Remediation.FixDynamicPortRange.Confirm",
            [
                "netsh int ipv4 set dynamicport tcp start=49152 num=16384",
                "netsh int ipv6 set dynamicport tcp start=49152 num=16384"
            ]);
}
