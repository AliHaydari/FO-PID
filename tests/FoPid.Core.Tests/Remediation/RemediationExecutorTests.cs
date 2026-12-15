using FoPid.Core.Model;
using FoPid.Core.Platform;
using FoPid.Core.Providers;
using FoPid.Core.Remediation;
using Xunit;

namespace FoPid.Core.Tests.Remediation;

public sealed class RemediationExecutorTests
{
    [Fact]
    public void CloseProcess_refuses_a_reused_pid()
    {
        const int pid = int.MaxValue;
        var first = new StubProcessInspector().Get(pid) with { StartTime = new DateTime(2026, 1, 1) };
        var replacement = first with { StartTime = first.StartTime!.Value.AddSeconds(1) };
        var executor = new RemediationExecutor(new StubProcessRunner(), new StubNetshRunner(),
            new StubElevationContext(isElevated: true), new StubProcessInspector(replacement));

        Assert.Equal(ProcessCloseOutcome.TargetChanged, executor.CloseProcess(first, force: true));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(-1)]
    public void CloseProcess_refuses_protected_system_processes_and_itself(int processId)
    {
        var pid = processId < 0 ? Environment.ProcessId : processId;
        var target = new StubProcessInspector().Get(pid) with { StartTime = new DateTime(2026, 1, 1) };
        var executor = new RemediationExecutor(new StubProcessRunner(), new StubNetshRunner(),
            new StubElevationContext(isElevated: true), new StubProcessInspector(target));

        Assert.Equal(ProcessCloseOutcome.Blocked, executor.CloseProcess(target, force: true));
    }

    [Theory]
    [InlineData(true, true, "same process")]
    [InlineData(false, false, "no longer owns")]
    public async Task ExecuteAsync_refuses_stale_process_or_socket_before_trying_to_end_it(
        bool reusedPid, bool stillListening, string expectedReason)
    {
        const int pid = int.MaxValue;
        var observed = new StubProcessInspector().Get(pid) with { StartTime = new DateTime(2026, 1, 1) };
        var current = reusedPid ? observed with { StartTime = observed.StartTime!.Value.AddSeconds(1) } : observed;
        var listener = new SocketOwner(PortProtocol.Tcp, "127.0.0.1", 8283, null, 0, TcpConnState.Listen, pid, false);
        var sockets = new Fakes.FakeSocketTableProvider { Sockets = stillListening ? [listener] : [] };
        var executor = new RemediationExecutor(
            new StubProcessRunner(), new StubNetshRunner(), new StubElevationContext(isElevated: true),
            new StubProcessInspector(current), socketTable: sockets);
        var diagnosis = EmptyDiagnosis() with
        {
            Verdict = PortVerdict.OccupiedByProcess, Processes = [observed], SocketOwners = [listener]
        };
        var option = new RemediationOption("KILL_PROCESS", "title", "description", $"PID {pid} (stub)",
            false, false, RemediationRisk.High, "confirm", []);

        var result = await executor.ExecuteAsync(option, diagnosis, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains(expectedReason, result.Message);
    }

    [Theory]
    [InlineData(PortVerdict.OccupiedByHttpSys, true)]
    [InlineData(PortVerdict.OccupiedByProcess, false)]
    public async Task ExecuteAsync_accepts_an_http_sys_url_registrant_without_its_own_socket(
        PortVerdict verdict, bool accepted)
    {
        const int pid = int.MaxValue;
        var observed = new StubProcessInspector().Get(pid) with { StartTime = new DateTime(2026, 1, 1) };
        var system = new SocketOwner(PortProtocol.Tcp, "0.0.0.0", 8283, null, 0, TcpConnState.Listen, 4, false);
        var registration = new HttpSysRegistration(pid, "stub", [], ["http://+:8283/"]);
        var executor = new RemediationExecutor(
            new StubProcessRunner(), new StubNetshRunner(), new StubElevationContext(isElevated: true),
            new StubProcessInspector(observed), socketTable: new Fakes.FakeSocketTableProvider { Sockets = [system] },
            httpSys: new Fakes.FakeHttpSysInspector { Registrations = [registration] });
        var diagnosis = EmptyDiagnosis() with
        {
            Verdict = verdict, Processes = [observed], SocketOwners = [system],
            HttpSysRegistrations = [registration]
        };
        var option = new RemediationOption("KILL_PROCESS", "title", "description", $"PID {pid} (stub)",
            false, false, RemediationRisk.High, "confirm", []);

        var result = await executor.ExecuteAsync(option, diagnosis, CancellationToken.None);

        // The stub PID does not exist, so getting past the ownership check ends in "already exited".
        Assert.Equal(accepted, result.Succeeded);
        Assert.Contains(accepted ? "already exited" : "no longer owns", result.Message);
    }

    [Theory]
    [InlineData(null, true, false)]
    [InlineData("http://+:8283/", false, false)]
    [InlineData("http://+:8284/", true, false)]
    [InlineData(null, true, true)]
    public async Task ExecuteAsync_refuses_to_kill_an_http_sys_registrant_after_it_releases_the_port(
        string? currentUrl, bool sameProcess, bool hasUnrelatedConnection)
    {
        const int pid = int.MaxValue;
        var observed = new StubProcessInspector().Get(pid) with { StartTime = new DateTime(2026, 1, 1) };
        var registration = new HttpSysRegistration(pid, "stub", [], ["http://+:8283/"]);
        var system = new SocketOwner(PortProtocol.Tcp, "0.0.0.0", 8283, null, 0, TcpConnState.Listen, 4, false);
        IReadOnlyList<SocketOwner> sockets = hasUnrelatedConnection
            ? [system, new SocketOwner(PortProtocol.Tcp, "::1", 8283, "::1", 443, TcpConnState.Established, pid, true)]
            : [system];
        var httpSys = new Fakes.FakeHttpSysInspector { Registrations = [registration] };
        var diagnosis = EmptyDiagnosis() with
        {
            Verdict = PortVerdict.OccupiedByHttpSys, Processes = [observed], SocketOwners = sockets,
            HttpSysRegistrations = [registration]
        };
        var option = new RemediationOption("KILL_PROCESS", "title", "description", $"PID {pid} (stub)",
            false, false, RemediationRisk.High, "confirm", []);
        var executor = new RemediationExecutor(
            new StubProcessRunner(), new StubNetshRunner(), new StubElevationContext(isElevated: true),
            new StubProcessInspector(observed), socketTable: new Fakes.FakeSocketTableProvider { Sockets = sockets },
            httpSys: httpSys);

        httpSys.Registrations = currentUrl is null
            ? []
            : [registration with { ProcessId = sameProcess ? pid : 1234, RegisteredUrls = [currentUrl] }];
        var result = await executor.ExecuteAsync(option, diagnosis, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("no longer owns", result.Message);
        Assert.Contains("8283", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_refuses_to_kill_using_a_partial_http_sys_snapshot()
    {
        const int pid = int.MaxValue;
        var observed = new StubProcessInspector().Get(pid) with { StartTime = new DateTime(2026, 1, 1) };
        var registration = new HttpSysRegistration(pid, "stub", [], ["http://+:8283/"]);
        var partialOutput = $"  ID: {pid}, image: stub\n  http://+:8283/\n";
        var netsh = new FailingNetshRunner(_ => Task.FromResult(new CommandResult(-1, partialOutput, "", TimedOut: true)));
        var executor = new RemediationExecutor(
            new StubProcessRunner(), netsh, new StubElevationContext(isElevated: true),
            new StubProcessInspector(observed), httpSys: new HttpSysInspector(netsh));
        var diagnosis = EmptyDiagnosis() with
        {
            Verdict = PortVerdict.OccupiedByHttpSys, Processes = [observed], HttpSysRegistrations = [registration]
        };
        var option = new RemediationOption("KILL_PROCESS_TREE", "title", "description", $"PID {pid} (stub)",
            false, false, RemediationRisk.High, "confirm", []);

        var result = await executor.ExecuteAsync(option, diagnosis, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("8283", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_kill_process_pid4_is_refused()
    {
        var executor = CreateExecutor(isElevated: true);
        var option = new RemediationOption(
            "KILL_PROCESS",
            "Remediation.KillProcess.Title",
            "Remediation.KillProcess.Description",
            "PID 4 (System)",
            RequiresElevation: false,
            RequiresReboot: false,
            RemediationRisk.High,
            "Remediation.KillProcess.Confirm",
            ["taskkill /PID 4"]);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("protected", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_kill_process_self_is_refused()
    {
        var executor = CreateExecutor(isElevated: true);
        var selfPid = Environment.ProcessId;
        var option = new RemediationOption(
            "KILL_PROCESS",
            "Remediation.KillProcess.Title",
            "Remediation.KillProcess.Description",
            $"PID {selfPid} (fopid)",
            RequiresElevation: false,
            RequiresReboot: false,
            RemediationRisk.High,
            "Remediation.KillProcess.Confirm",
            [$"taskkill /PID {selfPid}"]);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("FO-PID", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_kill_elevated_target_without_elevation_suggests_relaunch()
    {
        var executor = CreateExecutor(
            isElevated: false,
            processInspector: new StubProcessInspector(new ProcessInfo(
                4242, "dotnet", null, null, null, null, true, null, null, null, false, null, false, null, [])));

        var option = new RemediationOption(
            "KILL_PROCESS",
            "Remediation.KillProcess.Title",
            "Remediation.KillProcess.Description",
            "PID 4242 (dotnet)",
            RequiresElevation: true,
            RequiresReboot: false,
            RemediationRisk.High,
            "Remediation.KillProcess.Confirm",
            ["taskkill /PID 4242"]);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.NotNull(result.SuggestedFollowUp);
        Assert.Equal("RELAUNCH_ELEVATED", result.SuggestedFollowUp!.Id);
    }

    [Fact]
    public async Task ExecuteAsync_copy_commands_throws_not_supported()
    {
        var executor = CreateExecutor(isElevated: true);
        var option = new RemediationOption(
            "COPY_COMMANDS",
            "Remediation.CopyCommands.Title",
            "Remediation.CopyCommands.Description",
            null,
            RequiresElevation: false,
            RequiresReboot: false,
            RemediationRisk.Low,
            "Remediation.CopyCommands.Confirm",
            ["echo copy"]);

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None));
    }

    [Fact]
    public async Task ExecuteAsync_elevated_action_without_elevation_suggests_relaunch()
    {
        var executor = CreateExecutor(isElevated: false);
        var option = new RemediationOption(
            "RESTART_WINNAT",
            "Remediation.RestartWinnat.Title",
            "Remediation.RestartWinnat.Description",
            null,
            RequiresElevation: true,
            RequiresReboot: false,
            RemediationRisk.Medium,
            "Remediation.RestartWinnat.Confirm",
            ["net stop winnat", "net start winnat"]);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("RELAUNCH_ELEVATED", result.SuggestedFollowUp?.Id);
    }

    [Fact]
    public async Task ExecuteAsync_kill_parent_process_is_refused()
    {
        const int parentPid = 424242;
        var executor = CreateExecutor(
            isElevated: true,
            processInspector: new ParentAwareProcessInspector(parentPid));

        var option = new RemediationOption(
            "KILL_PROCESS",
            "Remediation.KillProcess.Title",
            "Remediation.KillProcess.Description",
            $"PID {parentPid} (parent)",
            RequiresElevation: false,
            RequiresReboot: false,
            RemediationRisk.High,
            "Remediation.KillProcess.Confirm",
            [$"taskkill /PID {parentPid}"]);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("parent", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_uac_declined_returns_friendly_cancellation()
    {
        var executor = new RemediationExecutor(
            new UacDecliningProcessRunner(),
            new StubNetshRunner(),
            new StubElevationContext(isElevated: true),
            new StubProcessInspector());

        var option = new RemediationOption(
            "RESTART_WINNAT",
            "Remediation.RestartWinnat.Title",
            "Remediation.RestartWinnat.Description",
            null,
            RequiresElevation: true,
            RequiresReboot: false,
            RemediationRisk.Medium,
            "Remediation.RestartWinnat.Confirm",
            ["net stop winnat", "net start winnat"]);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("cancel", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_restarts_stopped_service_when_a_later_command_fails()
    {
        var processRunner = new RecordingProcessRunner();
        var executor = new RemediationExecutor(
            processRunner,
            new FailingNetshRunner(),
            new StubElevationContext(isElevated: true),
            new StubProcessInspector());

        var option = new RemediationOption(
            "RESERVE_PORT_PERSISTENT",
            "Remediation.ReservePortPersistent.Title",
            "Remediation.ReservePortPersistent.Description",
            "port 8283",
            RequiresElevation: true,
            RequiresReboot: false,
            RemediationRisk.Medium,
            "Remediation.ReservePortPersistent.Confirm",
            [
                "net stop winnat",
                "netsh int ipv4 add excludedportrange protocol=tcp startport=8283 numberofports=1 store=persistent",
                "net start winnat"
            ]);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(["stop winnat", "start winnat"], processRunner.Arguments);
    }

    [Fact]
    public async Task ExecuteAsync_restores_WinNAT_when_netsh_cannot_start()
    {
        var processRunner = new RecordingProcessRunner();
        var netsh = new FailingNetshRunner(_ => throw new System.ComponentModel.Win32Exception(5));
        var executor = new RemediationExecutor(
            processRunner, netsh, new StubElevationContext(isElevated: true), new StubProcessInspector());
        var option = FoPid.Core.Diagnostics.RemediationPlanner.CreateReservePortPersistent(8283, PortProtocol.Tcp, [false]);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(["stop winnat", "start winnat"], processRunner.Arguments);
    }

    [Fact]
    public async Task ExecuteAsync_restores_WinNAT_before_propagating_cancellation()
    {
        using var cancellation = new CancellationTokenSource();
        var processRunner = new RecordingProcessRunner();
        var netsh = new FailingNetshRunner(token =>
        {
            cancellation.Cancel();
            return Task.FromCanceled<CommandResult>(token);
        });
        var executor = new RemediationExecutor(
            processRunner, netsh, new StubElevationContext(isElevated: true), new StubProcessInspector());
        var option = FoPid.Core.Diagnostics.RemediationPlanner.CreateReservePortPersistent(8283, PortProtocol.Tcp, [false]);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            executor.ExecuteAsync(option, EmptyDiagnosis(), cancellation.Token));

        Assert.Equal(["stop winnat", "start winnat"], processRunner.Arguments);
        Assert.False(processRunner.Tokens[1].CanBeCanceled);
    }

    [Fact]
    public async Task ExecuteAsync_remove_reserved_port_rereads_the_registry_and_keeps_other_entries()
    {
        var processRunner = new RecordingProcessRunner();
        var reserved = new Fakes.FakeReservedPortsProvider { Entries = ["1000-1010"] };
        var executor = new RemediationExecutor(
            processRunner, new StubNetshRunner(), new StubElevationContext(isElevated: true), new StubProcessInspector(), reserved);
        var option = FoPid.Core.Diagnostics.RemediationPlanner.CreateRemoveReservedPort(1005);
        reserved.Entries = ["1000-1010", "9000-9100", "junk"];

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(["1000-1004", "1006-1010", "9000-9100", "junk"], reserved.Entries);
        Assert.Empty(processRunner.Arguments);
    }

    [Fact]
    public async Task ExecuteAsync_remove_reserved_port_deletes_the_value_when_nothing_remains()
    {
        var reserved = new Fakes.FakeReservedPortsProvider { Entries = ["1005-1005"] };
        var executor = new RemediationExecutor(
            new StubProcessRunner(), new StubNetshRunner(), new StubElevationContext(isElevated: true),
            new StubProcessInspector(), reserved);
        var option = FoPid.Core.Diagnostics.RemediationPlanner.CreateRemoveReservedPort(1005);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Null(reserved.Entries);
    }

    [Fact]
    public async Task ExecuteAsync_remove_reserved_port_succeeds_without_writing_when_no_longer_reserved()
    {
        var reserved = new Fakes.FakeReservedPortsProvider
        {
            Entries = ["2000-2010"],
            WriteException = new InvalidOperationException("must not write")
        };
        var executor = new RemediationExecutor(
            new StubProcessRunner(), new StubNetshRunner(), new StubElevationContext(isElevated: true),
            new StubProcessInspector(), reserved);
        var option = FoPid.Core.Diagnostics.RemediationPlanner.CreateRemoveReservedPort(1005);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Contains("no longer reserved", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_remove_reserved_port_turns_registry_access_errors_into_failure()
    {
        var reserved = new Fakes.FakeReservedPortsProvider
        {
            Entries = ["1000-1010"],
            WriteException = new UnauthorizedAccessException("denied")
        };
        var executor = new RemediationExecutor(
            new StubProcessRunner(), new StubNetshRunner(), new StubElevationContext(isElevated: true),
            new StubProcessInspector(), reserved);
        var option = FoPid.Core.Diagnostics.RemediationPlanner.CreateRemoveReservedPort(1005);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("denied", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_add_firewall_rule_is_dispatched_to_the_command_runner()
    {
        var executor = CreateExecutor(isElevated: true);
        var option = FoPid.Core.Diagnostics.RemediationPlanner.CreateAddFirewallRule(8080, PortProtocol.Tcp, @"C:\app.exe", "private");

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.True(result.Succeeded);
    }

    private static RemediationExecutor CreateExecutor(
        bool isElevated,
        IProcessInspector? processInspector = null) =>
        new(
            new StubProcessRunner(),
            new StubNetshRunner(),
            new StubElevationContext(isElevated),
            processInspector ?? new StubProcessInspector());

    private static PortDiagnosis EmptyDiagnosis() =>
        new(
            8283,
            PortProtocol.Tcp,
            PortVerdict.Free,
            DateTimeOffset.UtcNow,
            TimeSpan.Zero,
            true,
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            false,
            null,
            false,
            [],
            [],
            []);

    private sealed class StubProcessRunner : IProcessRunner
    {
        public Task<CommandResult> RunAsync(
            string fileName,
            string arguments,
            TimeSpan timeout,
            bool elevate,
            CancellationToken ct) =>
            Task.FromResult(new CommandResult(0, string.Empty, string.Empty, false));
    }

    private sealed class RecordingProcessRunner : IProcessRunner
    {
        public List<string> Arguments { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];

        public Task<CommandResult> RunAsync(
            string fileName,
            string arguments,
            TimeSpan timeout,
            bool elevate,
            CancellationToken ct)
        {
            Arguments.Add(arguments);
            Tokens.Add(ct);
            return Task.FromResult(new CommandResult(0, string.Empty, string.Empty, false));
        }
    }

    private sealed class FailingNetshRunner(
        Func<CancellationToken, Task<CommandResult>>? fail = null) : INetshRunner
    {
        public Task<CommandResult> RunAsync(
            string arguments,
            TimeSpan timeout,
            bool elevate,
            CancellationToken ct) =>
            fail?.Invoke(ct) ?? Task.FromResult(new CommandResult(1, string.Empty, "failed", false));
    }

    private sealed class StubNetshRunner : INetshRunner
    {
        public Task<CommandResult> RunAsync(
            string arguments,
            TimeSpan timeout,
            bool elevate,
            CancellationToken ct) =>
            Task.FromResult(new CommandResult(0, string.Empty, string.Empty, false));
    }

    private sealed class StubElevationContext : IElevationContext
    {
        public StubElevationContext(bool isElevated) => IsElevated = isElevated;
        public bool IsElevated { get; }
        public bool TryRelaunchElevated(string? argumentsToPreserve) => false;
    }

    private sealed class StubProcessInspector : IProcessInspector
    {
        private readonly ProcessInfo? _override;

        public StubProcessInspector(ProcessInfo? processOverride = null) => _override = processOverride;

        public ProcessInfo Get(int processId)
        {
            if (_override is not null && _override.ProcessId == processId)
                return _override;

            return new ProcessInfo(
                processId,
                "stub",
                null,
                null,
                null,
                null,
                false,
                null,
                null,
                null,
                false,
                null,
                false,
                null,
                []);
        }

        public IReadOnlyList<ProcessInfo> GetMany(IEnumerable<int> processIds) =>
            processIds.Select(Get).ToList();

        public IReadOnlyList<ProcessInfo> GetFamily(ProcessInfo process) => [];
        public IReadOnlyList<ProcessInfo> GetDotnetProcesses() => [];
    }

    private sealed class ParentAwareProcessInspector : IProcessInspector
    {
        private readonly int _parentPid;

        public ParentAwareProcessInspector(int parentPid) => _parentPid = parentPid;

        public ProcessInfo Get(int processId)
        {
            if (processId == Environment.ProcessId)
            {
                return new ProcessInfo(
                    processId,
                    "fopid",
                    null,
                    null,
                    null,
                    null,
                    false,
                    null,
                    null,
                    _parentPid,
                    false,
                    null,
                    false,
                    null,
                    []);
            }

            return new ProcessInfo(
                processId,
                "parent",
                null,
                null,
                null,
                null,
                false,
                null,
                null,
                null,
                false,
                null,
                false,
                null,
                []);
        }

        public IReadOnlyList<ProcessInfo> GetMany(IEnumerable<int> processIds) =>
            processIds.Select(Get).ToList();

        public IReadOnlyList<ProcessInfo> GetFamily(ProcessInfo process) => [];
        public IReadOnlyList<ProcessInfo> GetDotnetProcesses() => [];
    }

    private sealed class UacDecliningProcessRunner : IProcessRunner
    {
        public Task<CommandResult> RunAsync(
            string fileName,
            string arguments,
            TimeSpan timeout,
            bool elevate,
            CancellationToken ct)
        {
            if (elevate)
                throw new OperationCanceledException("UAC prompt declined.");

            return Task.FromResult(new CommandResult(0, string.Empty, string.Empty, false));
        }
    }
}
