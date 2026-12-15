using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class ProjectHealthTests
{
    private readonly DiagnosticTestHarness _data = new();

    private PortCheckViewModel Create(IPortDiagnosticEngine? engine = null)
    {
        var settings = new InMemorySettingsStore();
        var lists = new EmptyPortLists();
        return new PortCheckViewModel(engine ?? _data.CreateEngine(), null!, lists, settings, null!,
            new Localizer(settings), null!, lists, null!, null!);
    }

    private static ProfilePort Target(int port, PortExpectation expectation, string name = "",
        PortProtocol protocol = PortProtocol.Tcp) =>
        new() { Port = port, Protocol = protocol, ServiceName = name, Expectation = expectation };

    [Fact]
    public async Task Ready_requires_all_configured_ports_and_ignores_report_only_rows()
    {
        _data.SocketTable.Sockets = [
            new(PortProtocol.Tcp, "127.0.0.1", 5432, null, 0, TcpConnState.Listen, 42, false),
            new(PortProtocol.Udp, "0.0.0.0", 53, null, 0, TcpConnState.Unknown, 43, false)
        ];
        _data.ProcessInspector.Processes[42] = _data.ProcessInspector.Get(42) with { Name = "postgres" };
        var vm = Create();
        vm.SelectedProfile = new ProjectProfile
        {
            Ports = [
                Target(5432, PortExpectation.Listening, "Database"),
                Target(53, PortExpectation.Listening, "DNS", PortProtocol.Udp),
                Target(53, PortExpectation.Free, "API"),
                new() { Port = 6379 }
            ]
        };

        await vm.CheckProfileCommand.ExecuteAsync(null);

        Assert.Equal([PortHealth.Passed, PortHealth.Passed, PortHealth.Passed, PortHealth.ReportOnly],
            vm.ProfileResults.Select(r => r.Health));
        Assert.Equal(InfoBarSeverity.Success, vm.ProfileSeverity);
        Assert.Contains("3/3", vm.ProfileSummary);
        Assert.Equal("Database", vm.ProfileResults[0].ServiceName);
        Assert.Equal("postgres (PID 42)", vm.ProfileResults[0].Owner);
        Assert.Equal("53/UDP", vm.ProfileResults[1].Label);
        Assert.Equal(vm.Loc["Health.Listening"], vm.ProfileResults[1].ExpectedText);
        Assert.Equal(vm.Loc["Health.Free"], vm.ProfileResults[2].ExpectedText);
    }

    [Fact]
    public async Task Shared_http_port_shows_registered_owners_instead_of_the_system_listener()
    {
        var diagnosis = await _data.CreateEngine().DiagnoseAsync(80, PortProtocol.Tcp, default);
        var http = diagnosis with
        {
            Verdict = PortVerdict.OccupiedByHttpSys,
            SocketOwners = [new(PortProtocol.Tcp, "0.0.0.0", 80, null, 0, TcpConnState.Listen, 4, false)],
            HttpSysRegistrations = [new(50, @"C:\services\Api.exe", [], []), new(29, "Worker.exe", [], [])]
        };
        var vm = Create(new PendingEngine(Task.FromResult(http)));
        vm.SelectedProfile = new() { Ports = [Target(80, PortExpectation.Listening)] };

        await vm.CheckProfileCommand.ExecuteAsync(null);

        var row = Assert.Single(vm.ProfileResults);
        Assert.True(row.Passed);
        Assert.Equal("Worker.exe (PID 29) · Api.exe (PID 50)", row.Owner);
    }

    [Fact]
    public async Task Failed_requirements_take_priority_over_unknown_and_recheck_replaces_the_result()
    {
        _data.SocketTable.Sockets = [
            new(PortProtocol.Tcp, "127.0.0.1", 5000, null, 0, TcpConnState.Listen, 101, false)
        ];
        _data.Probe.FailingPorts.Add(6000);
        var vm = Create();
        vm.SelectedProfile = new ProjectProfile
        {
            Ports = [
                Target(6379, PortExpectation.Listening),
                Target(5000, PortExpectation.Free),
                Target(6000, PortExpectation.Listening)
            ]
        };

        await vm.CheckProfileCommand.ExecuteAsync(null);

        Assert.Equal([PortHealth.Failed, PortHealth.Failed, PortHealth.Unknown], vm.ProfileResults.Select(r => r.Health));
        Assert.Equal(InfoBarSeverity.Error, vm.ProfileSeverity);
        Assert.Contains("0/3", vm.ProfileSummary);

        _data.SocketTable.Sockets = [
            new(PortProtocol.Tcp, "127.0.0.1", 6379, null, 0, TcpConnState.Listen, 102, false)
        ];
        await vm.CheckProfileCommand.ExecuteAsync(null);

        Assert.Equal(InfoBarSeverity.Warning, vm.ProfileSeverity);
        Assert.Contains("2/3", vm.ProfileSummary);
        vm.Loc.Language = AppLanguage.Persian;
        Assert.Contains("نامشخص", vm.ProfileSummary);
        Assert.Equal(vm.Loc["Health.Listening"], vm.ProfileResults[0].ExpectedText);
    }

    [Theory]
    [InlineData(PortVerdict.Free, PortExpectation.Listening, PortHealth.Failed)]
    [InlineData(PortVerdict.BlockedByExclusion, PortExpectation.Free, PortHealth.Failed)]
    [InlineData(PortVerdict.BlockedByReservation, PortExpectation.Listening, PortHealth.Failed)]
    [InlineData(PortVerdict.OccupiedByPortProxy, PortExpectation.Listening, PortHealth.Failed)]
    [InlineData(PortVerdict.OccupiedByProcess, PortExpectation.Free, PortHealth.Failed)]
    [InlineData(PortVerdict.Indeterminate, PortExpectation.Free, PortHealth.Unknown)]
    [InlineData(PortVerdict.Indeterminate, PortExpectation.Listening, PortHealth.Unknown)]
    public async Task Without_a_listener_blocked_or_inconclusive_ports_never_pass(
        PortVerdict verdict, PortExpectation expectation, PortHealth expected)
    {
        var diagnosis = await _data.CreateEngine().DiagnoseAsync(80, PortProtocol.Tcp, default);
        var vm = Create(new PendingEngine(Task.FromResult(diagnosis with { Verdict = verdict })));
        vm.SelectedProfile = new() { Ports = [Target(80, expectation)] };

        await vm.CheckProfileCommand.ExecuteAsync(null);

        Assert.Equal(expected, Assert.Single(vm.ProfileResults).Health);
    }

    [Fact]
    public async Task A_failed_diagnosis_is_unknown_and_does_not_report_ready()
    {
        var vm = Create(new PendingEngine(Task.FromException<PortDiagnosis>(new InvalidOperationException())));
        vm.SelectedProfile = new() { Ports = [Target(5000, PortExpectation.Free)] };
        await vm.CheckProfileCommand.ExecuteAsync(null);
        Assert.Equal(PortHealth.Unknown, Assert.Single(vm.ProfileResults).Health);
        Assert.Equal(InfoBarSeverity.Warning, vm.ProfileSeverity);
        Assert.False(vm.IsProfileChecking);
    }

    [Fact]
    public async Task A_profile_without_expectations_has_no_pass_or_fail_verdict()
    {
        var vm = Create();
        vm.SelectedProfile = new() { Ports = [new() { Port = 5000 }] };
        await vm.CheckProfileCommand.ExecuteAsync(null);
        Assert.Equal(PortHealth.ReportOnly, Assert.Single(vm.ProfileResults).Health);
        Assert.Equal(InfoBarSeverity.Informational, vm.ProfileSeverity);
        Assert.Equal(vm.Loc["Health.NoRules"], vm.ProfileSummary);
    }

    [Fact]
    public async Task Switching_projects_while_checking_discards_the_old_results()
    {
        var pending = new TaskCompletionSource<PortDiagnosis>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = Create(new PendingEngine(pending.Task));
        vm.SelectedProfile = new() { Ports = [Target(8080, PortExpectation.Free)] };

        var check = vm.CheckProfileCommand.ExecuteAsync(null);
        vm.SelectedProfile = new() { Ports = [Target(5432, PortExpectation.Listening)] };
        pending.SetResult(await _data.CreateEngine().DiagnoseAsync(8080, PortProtocol.Tcp, default));
        await check;

        Assert.Empty(vm.ProfileResults);
        Assert.False(vm.HasProfileResults);
        Assert.Equal(string.Empty, vm.ProfileSummary);
    }

    private sealed class PendingEngine(Task<PortDiagnosis> result) : IPortDiagnosticEngine
    {
        public Task<PortDiagnosis> DiagnoseAsync(int port, PortProtocol protocol, CancellationToken ct) => result;
    }
}
