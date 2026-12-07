using System.ComponentModel;
using System.Diagnostics;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Platform;
using FoPid.Core.Providers;

namespace FoPid.Core.Remediation;

public sealed class RemediationExecutor : IRemediationExecutor
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan NetshTimeout = TimeSpan.FromSeconds(15);
    private static readonly Regex PidArgumentPattern = new(@"PID\s+(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex ScStopPattern = new(@"^sc\s+stop\s+(\S+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly IProcessRunner _processRunner;
    private readonly INetshRunner _netshRunner;
    private readonly IElevationContext _elevation;
    private readonly IProcessInspector _processInspector;
    private readonly IReservedPortsProvider? _reservedPorts;
    private readonly ISocketTableProvider? _socketTable;
    private readonly IHttpSysInspector? _httpSys;

    public RemediationExecutor(
        IProcessRunner processRunner,
        INetshRunner netshRunner,
        IElevationContext elevation,
        IProcessInspector processInspector,
        IReservedPortsProvider? reservedPorts = null,
        ISocketTableProvider? socketTable = null,
        IHttpSysInspector? httpSys = null)
    {
        _reservedPorts = reservedPorts;
        _socketTable = socketTable;
        _httpSys = httpSys;
        _processRunner = processRunner;
        _netshRunner = netshRunner;
        _elevation = elevation;
        _processInspector = processInspector;
    }

    public Task<RemediationResult> ExecuteAsync(
        RemediationOption option,
        PortDiagnosis diagnosis,
        CancellationToken ct) =>
        ExecuteCoreAsync(option, diagnosis, ct);

    public ProcessCloseOutcome CloseProcess(ProcessInfo target, bool force)
    {
        var pid = target.ProcessId;
        var current = _processInspector.Get(pid);
        var validation = ValidateKillTarget(pid, current.Name, current.IsElevated);
        if (validation is not null)
            return validation.SuggestedFollowUp is null ? ProcessCloseOutcome.Blocked : ProcessCloseOutcome.AccessDenied;

        if (target.StartTime is not { } startTime || current.StartTime != startTime
            || !string.Equals(target.Name, current.Name, StringComparison.OrdinalIgnoreCase)
            || (target.ExecutablePath is not null
                && !string.Equals(target.ExecutablePath, current.ExecutablePath, StringComparison.OrdinalIgnoreCase)))
            return ProcessCloseOutcome.TargetChanged;

        try
        {
            using var process = Process.GetProcessById(pid);
            // Keep the verified process object alive so Windows cannot reuse its PID during the action.
            _ = process.SafeHandle;
            if (process.StartTime != startTime)
                return ProcessCloseOutcome.TargetChanged;
            if (process.HasExited)
                return ProcessCloseOutcome.Exited;

            if (!force)
                return process.CloseMainWindow() ? ProcessCloseOutcome.CloseRequested : ProcessCloseOutcome.NoWindow;

            process.Kill();
            return process.WaitForExit(3000) ? ProcessCloseOutcome.Exited : ProcessCloseOutcome.EndRequested;
        }
        catch (ArgumentException)
        {
            return ProcessCloseOutcome.TargetChanged;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 5)
        {
            return ProcessCloseOutcome.AccessDenied;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            return ProcessCloseOutcome.Failed;
        }
    }

    private async Task<RemediationResult> ExecuteCoreAsync(
        RemediationOption option,
        PortDiagnosis diagnosis,
        CancellationToken ct)
    {
        try
        {
            return option.Id switch
            {
                "KILL_PROCESS" => await KillProcessAsync(option, diagnosis, entireTree: false, ct),
                "KILL_PROCESS_TREE" => await KillProcessAsync(option, diagnosis, entireTree: true, ct),
                "STOP_SERVICE" => await StopServiceAsync(option, ct),
                "RESTART_WINNAT" => await RunEquivalentCommandsAsync(option, ct),
                "DELETE_EXCLUSION" => await DeleteExclusionAsync(option, diagnosis, ct),
                "RESERVE_PORT_PERSISTENT" => await RunEquivalentCommandsAsync(option, ct),
                "FIX_DYNAMIC_PORT_RANGE" => await RunEquivalentCommandsAsync(option, ct),
                "REMOVE_RESERVED_PORT" => RemoveReservedPort(option),
                "ADD_FIREWALL_RULE" => await RunEquivalentCommandsAsync(option, ct),
                "DELETE_URLACL" => await DeleteUrlAclAsync(option, ct),
                "DELETE_PORTPROXY" => await DeletePortProxyAsync(option, ct),
                "RELAUNCH_ELEVATED" => await RelaunchElevatedAsync(),
                "COPY_COMMANDS" => throw new NotSupportedException("COPY_COMMANDS is handled by the UI layer."),
                _ => Fail($"Unknown remediation action '{option.Id}'.")
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Fail("Operation cancelled.");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return Fail("Operation cancelled.");
        }
    }

    private async Task<RemediationResult> KillProcessAsync(
        RemediationOption option,
        PortDiagnosis diagnosis,
        bool entireTree,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!TryParsePid(option.Argument, out var pid))
            return Fail($"Could not parse PID from '{option.Argument}'.");

        var procInfo = _processInspector.Get(pid);
        var validation = ValidateKillTarget(pid, procInfo.Name, procInfo.IsElevated);
        if (validation is not null)
            return validation;

        var expected = diagnosis.Processes.FirstOrDefault(p => p.ProcessId == pid);
        if (expected?.StartTime is not { } startTime || procInfo.StartTime != startTime)
            return Fail($"PID {pid} could not be verified as the same process. Check the port again.");

        var viaHttpSys = RemediationPlanner.IsHttpSysRegistrant(diagnosis, pid);
        if (viaHttpSys ? _httpSys is null : _socketTable is null)
            return Fail("Port ownership could not be verified.");

        var expectedSockets = diagnosis.SocketOwners.Where(s =>
            s.ProcessId == pid && s.LocalPort == diagnosis.Port && s.Protocol == diagnosis.Protocol).ToList();
        if (expectedSockets.Any(s => PortDiagnosticEngine.IsListener(s, diagnosis.Protocol)))
            expectedSockets.RemoveAll(s => !PortDiagnosticEngine.IsListener(s, diagnosis.Protocol));

        async Task<bool> StillOwnsPortAsync()
        {
            if (!viaHttpSys)
                return expectedSockets.Count > 0 && _socketTable!.GetAll().Any(expectedSockets.Contains);

            // HTTP.sys owns the socket, so verify the current URL registration for the app's PID.
            var registrations = await _httpSys!.GetRegistrationsAsync(ct);
            return registrations.Any(r => r.ProcessId == pid && PortDiagnosticEngine.HttpSysCoversPort(r, diagnosis.Port));
        }

        Process? process = null;
        try
        {
            if (!await StillOwnsPortAsync())
                return Fail($"PID {pid} no longer owns the selected port {diagnosis.Port} or ownership could not be verified. Check the port again.");

            try
            {
                process = Process.GetProcessById(pid);
            }
            catch (ArgumentException)
            {
                return Success("Process has already exited.");
            }

            // Retain a handle to the instance verified below rather than reopening a reused PID.
            _ = process.SafeHandle;
            if (process.StartTime != startTime)
                return Fail($"PID {pid} could not be verified as the same process. Check the port again.");

            ct.ThrowIfCancellationRequested();
            if (!entireTree && procInfo.HasMainWindow)
            {
                process.CloseMainWindow();
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
                if (!process.HasExited && !await StillOwnsPortAsync())
                    return Success($"PID {pid} no longer has verified ownership of port {diagnosis.Port}. Forced termination was skipped.");
            }

            ct.ThrowIfCancellationRequested();
            if (!process.HasExited)
                process.Kill(entireTree);

            var action = entireTree ? "Terminated process tree" : "Terminated process";
            return Success($"{action} {pid} ({procInfo.Name}).");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 5)
        {
            return Fail(
                "Access denied while terminating the process. Relaunch FO-PID as Administrator.",
                RemediationPlanner.CreateRelaunchElevated());
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return Fail("Operation cancelled.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            return Fail($"Could not verify or terminate PID {pid}: {ex.Message}");
        }
        finally
        {
            process?.Dispose();
        }
    }

    private RemediationResult? ValidateKillTarget(int pid, string? name, bool? isElevated)
    {
        if (pid == Environment.ProcessId)
            return Fail("Cannot terminate FO-PID itself.");

        var parentPid = _processInspector.Get(Environment.ProcessId).ParentProcessId;
        if (parentPid is not null && pid == parentPid.Value)
            return Fail("Cannot terminate the parent process of FO-PID.");

        if (ProtectedProcesses.IsHardBlocked(pid, name, out var reason))
            return Fail(reason);

        if (isElevated == true && !_elevation.IsElevated)
        {
            return Fail(
                "The target process is elevated. Relaunch FO-PID as Administrator.",
                RemediationPlanner.CreateRelaunchElevated());
        }

        return null;
    }

    private async Task<RemediationResult> StopServiceAsync(RemediationOption option, CancellationToken ct)
    {
        var elevationCheck = RequireElevation(option);
        if (elevationCheck is not null)
            return elevationCheck;

        var serviceName = ExtractServiceName(option);
        if (string.IsNullOrWhiteSpace(serviceName))
            return Fail("Could not determine the service name to stop.");

        try
        {
            using var controller = new ServiceController(serviceName);
            if (controller.Status == ServiceControllerStatus.Stopped)
                return Success($"Service '{serviceName}' is already stopped.");

            controller.Stop();
            controller.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
            return Success($"Stopped service '{serviceName}'.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or System.TimeoutException)
        {
            var result = await _processRunner.RunAsync(
                "sc.exe",
                $"stop {serviceName}",
                CommandTimeout,
                elevate: true,
                ct);

            if (result.ExitCode == 0)
                return Success($"Stopped service '{serviceName}'.");

            var detail = string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardOutput
                : result.StandardError;
            return Fail($"Failed to stop service '{serviceName}': {detail.Trim()}");
        }
    }

    private async Task<RemediationResult> DeleteExclusionAsync(
        RemediationOption option,
        PortDiagnosis diagnosis,
        CancellationToken ct)
    {
        var elevationCheck = RequireElevation(option);
        if (elevationCheck is not null)
            return elevationCheck;

        if (diagnosis.MatchingExclusions.Any(exclusion => !exclusion.IsAdministered))
        {
            return Fail(
                "Only administered exclusion ranges can be deleted. Use RESTART_WINNAT for auto-generated Hyper-V ranges.",
                diagnosis.Remediations.FirstOrDefault(remediation => remediation.Id == "RESTART_WINNAT"));
        }

        return await RunEquivalentCommandsAsync(option, ct);
    }

    // Re-reads the registry now: entries added since the diagnosis, or that the parser cannot read, must survive.
    private RemediationResult RemoveReservedPort(RemediationOption option)
    {
        var elevationCheck = RequireElevation(option);
        if (elevationCheck is not null)
            return elevationCheck;

        if (_reservedPorts is null || !int.TryParse(option.Argument, out var port) || port is < 1 or > 65535)
            return Fail("Cannot remove the reserved port: no registry access or invalid port.");

        try
        {
            var current = _reservedPorts.ReadRawEntries();
            var updated = RemediationPlanner.RemovePort(current, port);
            if (updated.SequenceEqual(current))
                return Success($"Port {port} is no longer reserved.");

            _reservedPorts.WriteRawEntries(updated);
            return Success($"Removed port {port} from the reserved port ranges.");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return Fail($"Could not update the ReservedPorts registry value: {ex.Message}");
        }
    }

    private async Task<RemediationResult> DeleteUrlAclAsync(RemediationOption option, CancellationToken ct)
    {
        var elevationCheck = RequireElevation(option);
        if (elevationCheck is not null)
            return elevationCheck;

        var url = option.Argument;
        if (string.IsNullOrWhiteSpace(url))
            return Fail("URL ACL target is missing.");

        var result = await _netshRunner.RunAsync(
            $"http delete urlacl url={url}",
            NetshTimeout,
            elevate: true,
            ct);

        return result.ExitCode == 0
            ? Success($"Deleted URL ACL for {url}.")
            : Fail(FormatCommandFailure("delete URL ACL", result));
    }

    private async Task<RemediationResult> DeletePortProxyAsync(RemediationOption option, CancellationToken ct)
    {
        var elevationCheck = RequireElevation(option);
        if (elevationCheck is not null)
            return elevationCheck;

        var command = option.EquivalentCommands.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(command))
            return Fail("Port proxy delete command is missing.");

        var result = await _netshRunner.RunAsync(
            command.StartsWith("netsh ", StringComparison.OrdinalIgnoreCase)
                ? command["netsh ".Length..]
                : command,
            NetshTimeout,
            elevate: true,
            ct);

        return result.ExitCode == 0
            ? Success($"Deleted port proxy rule for {option.Argument}.")
            : Fail(FormatCommandFailure("delete port proxy rule", result));
    }

    private Task<RemediationResult> RelaunchElevatedAsync()
    {
        var launched = _elevation.TryRelaunchElevated(null);
        return Task.FromResult(
            launched
                ? Success("Relaunching FO-PID as Administrator.", requiresReDiagnosis: false)
                : Fail("Elevation was declined or could not be started."));
    }

    private async Task<RemediationResult> RunEquivalentCommandsAsync(
        RemediationOption option,
        CancellationToken ct)
    {
        var elevationCheck = RequireElevation(option);
        if (elevationCheck is not null)
            return elevationCheck;

        if (option.EquivalentCommands.Count == 0)
            return Fail($"No commands are defined for {option.Id}.");

        const string startWinnat = "net start winnat";
        CommandResult? lastResult = null;
        string? failure = null;
        OperationCanceledException? cancellation = null;
        var winnatStopped = false;
        try
        {
            foreach (var command in option.EquivalentCommands)
            {
                ct.ThrowIfCancellationRequested();
                var isStop = command.Equals("net stop winnat", StringComparison.OrdinalIgnoreCase);
                var isStart = command.Equals(startWinnat, StringComparison.OrdinalIgnoreCase);
                // Wait for service transitions so cancellation cannot hide a successful stop.
                lastResult = await RunShellCommandAsync(command, isStop || isStart ? CancellationToken.None : ct);
                if (lastResult.ExitCode != 0)
                {
                    failure = FormatCommandFailure(option.Id, lastResult);
                    break;
                }

                if (isStop || isStart)
                    winnatStopped = isStop;
            }

            ct.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException ex)
        {
            if (ct.IsCancellationRequested)
                cancellation = ex;
            failure = "Operation cancelled.";
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            failure = "Operation cancelled.";
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            failure = $"{option.Id}: {ex.Message}";
        }
        finally
        {
            if (winnatStopped)
            {
                try
                {
                    var restart = await RunShellCommandAsync(startWinnat, CancellationToken.None);
                    if (restart.ExitCode != 0)
                        failure += " Could not restart WinNAT afterwards.";
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or OperationCanceledException)
                {
                    failure += $" Could not restart WinNAT afterwards: {ex.Message}";
                }
            }
        }

        if (cancellation is not null)
            throw new OperationCanceledException(failure, cancellation, ct);

        return failure is null ? Success(FormatSuccessMessage(option, lastResult)) : Fail(failure);
    }

    private async Task<CommandResult> RunShellCommandAsync(string command, CancellationToken ct)
    {
        if (command.StartsWith("netsh ", StringComparison.OrdinalIgnoreCase))
        {
            return await _netshRunner.RunAsync(
                command["netsh ".Length..],
                NetshTimeout,
                elevate: true,
                ct);
        }

        if (command.StartsWith("net ", StringComparison.OrdinalIgnoreCase))
        {
            return await _processRunner.RunAsync(
                Path.Combine(Environment.SystemDirectory, "net.exe"),
                command["net ".Length..],
                CommandTimeout,
                elevate: true,
                ct);
        }

        if (command.StartsWith("sc ", StringComparison.OrdinalIgnoreCase))
        {
            return await _processRunner.RunAsync(
                "sc.exe",
                command["sc ".Length..],
                CommandTimeout,
                elevate: true,
                ct);
        }

        var split = command.IndexOf(' ');
        if (split < 0)
            throw new InvalidOperationException($"Unsupported command format: {command}");

        return await _processRunner.RunAsync(
            split == 0 ? command : command[..split],
            command[(split + 1)..],
            CommandTimeout,
            elevate: true,
            ct);
    }

    private RemediationResult? RequireElevation(RemediationOption option)
    {
        if (!option.RequiresElevation || _elevation.IsElevated)
            return null;

        return Fail(
            $"{option.Id} requires administrator privileges. Relaunch FO-PID as Administrator.",
            RemediationPlanner.CreateRelaunchElevated());
    }

    private static bool TryParsePid(string? argument, out int pid)
    {
        pid = 0;
        if (string.IsNullOrWhiteSpace(argument))
            return false;

        var match = PidArgumentPattern.Match(argument);
        return match.Success && int.TryParse(match.Groups[1].Value, out pid);
    }

    private static string ExtractServiceName(RemediationOption option)
    {
        foreach (var command in option.EquivalentCommands)
        {
            var match = ScStopPattern.Match(command);
            if (match.Success)
                return match.Groups[1].Value;
        }

        return string.Empty;
    }

    private static string FormatCommandFailure(string action, CommandResult result)
    {
        var detail = string.IsNullOrWhiteSpace(result.StandardError)
            ? result.StandardOutput
            : result.StandardError;

        if (result.TimedOut)
            return $"{action} timed out.";

        var trimmed = detail.Trim();
        return string.IsNullOrWhiteSpace(trimmed)
            ? $"{action} failed with exit code {result.ExitCode}."
            : $"{action} failed: {trimmed}";
    }

    private static string FormatSuccessMessage(RemediationOption option, CommandResult? lastResult)
    {
        return option.Id switch
        {
            "RESTART_WINNAT" => "Restarted the Windows NAT (winnat) service.",
            "RESERVE_PORT_PERSISTENT" => $"Reserved port {option.Argument?.Replace("port ", string.Empty, StringComparison.OrdinalIgnoreCase)} persistently.",
            "FIX_DYNAMIC_PORT_RANGE" => "Restored the Windows-default TCP dynamic port range.",
            "DELETE_EXCLUSION" => $"Deleted exclusion range {option.Argument}.",
            _ => $"{option.Id} completed successfully."
        };
    }

    private static RemediationResult Success(string message, bool requiresReDiagnosis = true) =>
        new(true, message, requiresReDiagnosis);

    private static RemediationResult Fail(string message, RemediationOption? suggestedFollowUp = null) =>
        new(false, message, true, suggestedFollowUp);
}
