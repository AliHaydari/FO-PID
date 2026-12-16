using System.ComponentModel;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class ProjectWatchTests : IDisposable
{
    private readonly DiagnosticTestHarness _data = new();
    private readonly Toast _toast = new();
    private readonly ShellViewModel _shell;
    private readonly PortCheckViewModel _vm;

    public ProjectWatchTests()
    {
        var settings = new InMemorySettingsStore();
        var loc = new Localizer(settings);
        _shell = new(loc, null!, null!, new(), settings, null!, null!, new(null!, null!, null!, loc));
        _vm = Create(_data.CreateEngine());
    }

    private PortCheckViewModel Create(IPortDiagnosticEngine engine)
    {
        var lists = new EmptyPortLists();
        return new(engine, null!, lists, new InMemorySettingsStore(), null!, _shell.Loc, null!, lists, _toast, _shell);
    }

    public void Dispose()
    {
        if (_vm.IsProjectWatching)
            _vm.ToggleProjectWatchCommand.Execute(null);
    }

    private static ProjectProfile Project(params ProfilePort[] ports) => new() { Name = "Orders", Ports = [.. ports] };

    private static async Task ReadAsync(PortCheckViewModel vm, Action? start = null)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Changed(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(vm.ProjectWatchStatus) && vm.IsProjectWatching &&
                !vm.IsProfileChecking && vm.HasProfileResults)
                done.TrySetResult();
        }
        vm.PropertyChanged += Changed;
        try
        {
            start?.Invoke();
            await done.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        finally
        {
            vm.PropertyChanged -= Changed;
        }
    }

    [Fact]
    public void Watch_requires_a_nonempty_selected_profile()
    {
        Assert.False(_vm.ToggleProjectWatchCommand.CanExecute(null));
        _vm.SelectedProfile = Project();
        Assert.False(_vm.ToggleProjectWatchCommand.CanExecute(null));
        _vm.ToggleProjectWatchCommand.Execute(null);
        Assert.False(_vm.IsProjectWatching);
        Assert.Empty(_vm.ProjectWatchStatus);
    }

    [Fact]
    public async Task Watch_refreshes_automatically_and_groups_changes_without_repeating_notifications()
    {
        _vm.SelectedProfile = Project(
            new() { Port = 5000, ServiceName = "API", Expectation = PortExpectation.Listening, ExpectedProcess = "Orders.Api.dll" },
            new() { Port = 53, Protocol = PortProtocol.Udp, ServiceName = "DNS" },
            new() { Port = 6379, ServiceName = "Cache", Expectation = PortExpectation.Free },
            new() { Port = 5001 },
            new() { Port = 5002 });
        var api = new SocketOwner(PortProtocol.Tcp, "127.0.0.1", 5000, null, 0, TcpConnState.Listen, 42, false);
        var worker = api with { LocalPort = 5001, ProcessId = 44 };
        _data.SocketTable.Sockets = [api, worker];
        _data.ProcessInspector.Processes[42] = _data.ProcessInspector.Get(42) with { Name = "dotnet", CommandLine = "dotnet Billing.dll" };
        await ReadAsync(_vm, () => _vm.ToggleProjectWatchCommand.Execute(null));

        Assert.True(_vm.IsProjectWatching);
        Assert.False(_vm.CheckProfileCommand.CanExecute(null));
        Assert.Equal("1/2 checks passed", _vm.CompactProjectSummary);
        Assert.Equal("Wrong process", _vm.ProfileResults[0].WatchResult);
        Assert.Equal("Free", _vm.ProfileResults[1].WatchResult);
        Assert.Equal(InfoBarSeverity.Error, _vm.ProfileSeverity);
        Assert.Empty(_toast.Messages);
        _shell.ToggleCompactCommand.Execute(null);
        Assert.False(_vm.ShowCompactPort);

        _data.ProcessInspector.Processes[42] = _data.ProcessInspector.Get(42) with { CommandLine = "dotnet Orders.Api.dll" };
        _data.ProcessInspector.Processes[43] = _data.ProcessInspector.Get(43) with { Name = "dns" };
        _data.ProcessInspector.Processes[45] = _data.ProcessInspector.Get(45) with { Name = "worker" };
        await ReadAsync(_vm, () => _data.SocketTable.Sockets = [
            api, new(PortProtocol.Udp, "0.0.0.0", 53, null, 0, TcpConnState.Unknown, 43, false),
            worker with { ProcessId = 45 }, api with { LocalPort = 5002 }
        ]);

        Assert.Equal("2/2 checks passed", _vm.CompactProjectSummary);
        Assert.Equal(InfoBarSeverity.Success, _vm.ProfileSeverity);
        var (title, body) = Assert.Single(_toast.Messages);
        Assert.Equal("FO-PID · Orders", title);
        Assert.Contains("API · 5000/TCP · Passed · Orders.Api.dll · dotnet (PID 42)", body);
        Assert.Contains("DNS · 53/UDP · In use by a process · dns (PID 43)", body);
        Assert.Contains("5001/TCP · In use by a process · worker (PID 45)", body);
        Assert.EndsWith("+1 more", body);
        Assert.DoesNotContain("5002", body);
        Assert.DoesNotContain("Cache", body);
        Assert.Empty(_vm.Timeline);
        Assert.Null(_vm.Diagnosis);

        _shell.ToggleCompactCommand.Execute(null);
        _vm.Loc.Language = AppLanguage.Persian;
        Assert.Equal("توقف پایش", _vm.ProjectWatchLabel);
        Assert.Contains("موفق", _vm.CompactProjectSummary);
        await ReadAsync(_vm);
        Assert.Single(_toast.Messages);

        _vm.ToggleProjectWatchCommand.Execute(null);
        Assert.True(_vm.ShowCompactPort);
        Assert.True(_vm.CheckProfileCommand.CanExecute(null));
        Assert.Empty(_vm.ProjectWatchStatus);
        Assert.Equal(5, _vm.ProfileResults.Length);
    }

    [Fact]
    public async Task A_new_session_ignores_old_check_results_and_survives_a_failed_port()
    {
        var engine = new FailingEngine(_data.CreateEngine());
        var vm = Create(engine);
        vm.SelectedProfile = Project(new() { Port = 80 }, new() { Port = 81 });
        await vm.CheckProfileCommand.ExecuteAsync(null);
        engine.Fail = true;
        try
        {
            await ReadAsync(vm, () => vm.ToggleProjectWatchCommand.Execute(null));
            Assert.Equal("Report only · 2 ports", vm.CompactProjectSummary);
            Assert.Equal(vm.Loc["Verdict.Indeterminate.Short"], vm.ProfileResults[0].WatchResult);
            Assert.Equal("Free", vm.ProfileResults[1].WatchResult);
            Assert.Empty(_toast.Messages);
        }
        finally
        {
            vm.SelectedProfile = null;
        }
        Assert.False(vm.IsProjectWatching);
        Assert.Empty(vm.ProfileResults);
        Assert.False(vm.ToggleProjectWatchCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Switching_or_stopping_while_busy_cancels_the_batch_and_drops_late_results(bool switchProfile)
    {
        var pending = new PendingEngine();
        var vm = Create(pending);
        vm.SelectedProfile = Project(new ProfilePort { Port = 80 });
        vm.ToggleProjectWatchCommand.Execute(null);
        var token = await pending.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(vm.IsProfileChecking);
        Assert.True(vm.ToggleProjectWatchCommand.CanExecute(null));
        Assert.Equal(vm.Loc["Watch.Starting"], vm.ProjectWatchStatus);
        await vm.CheckProfileCommand.ExecuteAsync(null);
        Assert.Equal(1, pending.Calls);

        if (switchProfile)
            vm.SelectedProfile = Project(new ProfilePort { Port = 81 });
        else
            vm.ToggleProjectWatchCommand.Execute(null);

        Assert.True(token.IsCancellationRequested);
        Assert.False(vm.IsProjectWatching);
        Assert.False(vm.IsProfileChecking);
        Assert.Empty(vm.ProfileResults);
        pending.Result.SetResult(await _data.CreateEngine().DiagnoseAsync(80, PortProtocol.Tcp, TestContext.Current.CancellationToken));
        Assert.Empty(_toast.Messages);
    }

    [Fact]
    public async Task Owner_comparison_handles_reordering_pid_reuse_and_temporarily_missing_start_times()
    {
        var a = new SocketOwner(PortProtocol.Udp, "0.0.0.0", 53, null, 0, TcpConnState.Unknown, 42, false);
        var b = a with { ProcessId = 43 };
        _data.SocketTable.Sockets = [a, b];
        var port = new ProfilePort { Port = 53, Protocol = PortProtocol.Udp };
        var first = _data.ProcessInspector.Get(42) with { Name = "dns", StartTime = new DateTime(2026, 1, 1) };
        _data.ProcessInspector.Processes[42] = first;
        var diagnosis = await _data.CreateEngine().DiagnoseAsync(53, PortProtocol.Udp, TestContext.Current.CancellationToken);
        var row = new ProfileResultRow(port, diagnosis, _vm.Loc);
        ProfileResultRow Row(SocketOwner[] sockets, DateTime? started) => new(port,
            diagnosis with { SocketOwners = sockets, Processes = [first with { StartTime = started }] }, _vm.Loc);

        Assert.True(row.SameState(Row([b, a, a], null)));
        Assert.False(row.SameState(Row([b, a], first.StartTime!.Value.AddMinutes(1))));
        Assert.False(row.SameState(Row([a], first.StartTime)));
    }

    private sealed class Toast : IToastService
    {
        public List<(string Title, string Body)> Messages { get; } = [];
        public void Show(string title, string body) => Messages.Add((title, body));
    }

    private sealed class FailingEngine(IPortDiagnosticEngine inner) : IPortDiagnosticEngine
    {
        public bool Fail { get; set; }
        public Task<PortDiagnosis> DiagnoseAsync(int port, PortProtocol protocol, CancellationToken ct) =>
            Fail && port == 80 ? Task.FromException<PortDiagnosis>(new IOException()) : inner.DiagnoseAsync(port, protocol, ct);
    }

    private sealed class PendingEngine : IPortDiagnosticEngine
    {
        public int Calls;
        public TaskCompletionSource<CancellationToken> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<PortDiagnosis> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<PortDiagnosis> DiagnoseAsync(int port, PortProtocol protocol, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            Started.TrySetResult(ct);
            return Result.Task;
        }
    }
}
