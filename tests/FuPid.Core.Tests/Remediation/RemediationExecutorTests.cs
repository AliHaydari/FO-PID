using FuPid.Core.Model;
using FuPid.Core.Platform;
using FuPid.Core.Providers;
using FuPid.Core.Remediation;
using Xunit;

namespace FuPid.Core.Tests.Remediation;

public sealed class RemediationExecutorTests
{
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
            $"PID {selfPid} (fupid)",
            RequiresElevation: false,
            RequiresReboot: false,
            RemediationRisk.High,
            "Remediation.KillProcess.Confirm",
            [$"taskkill /PID {selfPid}"]);

        var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("FU-PID", result.Message, StringComparison.OrdinalIgnoreCase);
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
                    "fupid",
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
