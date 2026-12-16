using System.ComponentModel;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Diagnostics;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class TimelineTests : IDisposable
{
    private readonly DiagnosticTestHarness _data = new();
    private readonly Toast _toast = new();
    private readonly PortCheckViewModel _vm;

    public TimelineTests()
    {
        var settings = new InMemorySettingsStore();
        var lists = new EmptyPortLists();
        var loc = new Localizer(settings);
        var shell = new ShellViewModel(loc, null!, null!, new(), settings, null!, null!, new(null!, null!, null!, loc));
        _vm = new(_data.CreateEngine(), null!, lists, settings, null!, loc, null!, lists, _toast, shell);
    }

    public void Dispose() => _vm.IsWatching = false;

    private static SocketOwner Listener(int pid) =>
        new(PortProtocol.Tcp, "127.0.0.1", 8081, null, 0, TcpConnState.Listen, pid, false);

    private async Task WaitForReadingAsync(Action start)
    {
        var tick = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChange(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(_vm.WatchStatusText) && _vm.HasTimeline
                && _vm.WatchStatusText != _vm.Loc["Watch.Starting"])
                tick.TrySetResult();
        }
        _vm.PropertyChanged += OnChange;
        try
        {
            start();
            await tick.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        finally
        {
            _vm.PropertyChanged -= OnChange;
        }
    }

    private Task StartAsync() => WaitForReadingAsync(() => _vm.IsWatching = true);

    [Fact]
    public async Task Watch_tracks_the_initial_reading_and_automatic_changes_newest_first()
    {
        await StartAsync();
        var first = Assert.Single(_vm.Timeline);
        Assert.True(first.IsInitial);
        Assert.Equal(PortVerdict.Free, first.Verdict);
        Assert.Equal(_vm.Diagnosis!.CheckedAt.ToLocalTime(), first.CheckedAt);
        Assert.Empty(_toast.Messages);

        _data.ProcessInspector.Processes[42] = _data.ProcessInspector.Get(42) with
        {
            Name = "dotnet", CommandLine = @"dotnet C:\work\Shop.Api.dll --password private"
        };
        await WaitForReadingAsync(() => _data.SocketTable.Sockets = [Listener(42)]);

        Assert.Equal([PortVerdict.OccupiedByProcess, PortVerdict.Free], _vm.Timeline.Select(e => e.Verdict));
        Assert.False(_vm.Timeline[0].IsInitial);
        Assert.Equal("8081/TCP", _vm.Timeline[0].Target.Label);
        Assert.Equal("Shop.Api.dll · dotnet (PID 42)", _vm.Timeline[0].Owner);
        Assert.Contains(_vm.Timeline[0].Owner, Assert.Single(_toast.Messages));
        Assert.Same(first, _vm.Timeline[1]);
        _data.SocketTable.Sockets = [];
        await _vm.CheckCommand.ExecuteAsync(null);
        Assert.Equal([PortVerdict.Free, PortVerdict.OccupiedByProcess, PortVerdict.Free], _vm.Timeline.Select(e => e.Verdict));
        Assert.Empty(_vm.Timeline[0].Owner);
        Assert.Equal(2, _toast.Messages.Count);
    }

    [Fact]
    public async Task Only_listener_changes_count_even_if_the_first_process_does_not_change()
    {
        var client = Listener(11) with { State = TcpConnState.Established };
        var first = Listener(20);
        var second = Listener(30);
        _data.SocketTable.Sockets = [client, first, second];
        await StartAsync();
        var initial = Assert.Single(_vm.Timeline);
        Assert.DoesNotContain("PID 11", initial.Owner);
        Assert.Contains("PID 20", initial.Owner);
        Assert.Contains("PID 30", initial.Owner);

        _data.SocketTable.Sockets = [second, first, first with { LocalAddress = "::" }];
        await _vm.CheckCommand.ExecuteAsync(null);
        Assert.Single(_vm.Timeline);
        Assert.Empty(_toast.Messages);

        _data.SocketTable.Sockets = [first, Listener(40)];
        await _vm.CheckCommand.ExecuteAsync(null);
        Assert.Equal(2, _vm.Timeline.Length);
        Assert.Contains("PID 40", _vm.Timeline[0].Owner);
        Assert.DoesNotContain("PID 30", Assert.Single(_toast.Messages));
    }

    [Fact]
    public async Task Missing_process_metadata_during_exit_is_not_an_owner_change()
    {
        _data.SocketTable.Sockets = [Listener(42)];
        var known = _data.ProcessInspector.Get(42) with { Name = "pwsh", StartTime = new DateTime(2026, 1, 1) };
        _data.ProcessInspector.Processes[42] = known;
        await StartAsync();
        _data.ProcessInspector.Processes[42] = known with { Name = "<exited>", StartTime = null };
        await _vm.CheckCommand.ExecuteAsync(null);
        _data.SocketTable.Sockets = [];
        await _vm.CheckCommand.ExecuteAsync(null);

        Assert.Equal([PortVerdict.Free, PortVerdict.OccupiedByProcess], _vm.Timeline.Select(e => e.Verdict));
        Assert.Equal("pwsh (PID 42)", _vm.Timeline[1].Owner);
        Assert.Equal(_vm.Loc.Format("Watch.NowFree", 8081), Assert.Single(_toast.Messages));
    }

    [Fact]
    public async Task Reused_pid_with_a_different_start_time_is_a_new_owner()
    {
        _data.SocketTable.Sockets = [Listener(42)];
        var process = _data.ProcessInspector.Get(42) with { StartTime = new DateTime(2026, 1, 1) };
        _data.ProcessInspector.Processes[42] = process;
        await StartAsync();
        _data.ProcessInspector.Processes[42] = process with { StartTime = process.StartTime?.AddMinutes(1) };
        await _vm.CheckCommand.ExecuteAsync(null);
        Assert.Equal(2, _vm.Timeline.Length);
        Assert.Single(_toast.Messages);
    }

    [Fact]
    public async Task Http_sys_tracks_the_registered_process_instead_of_system()
    {
        var diagnosis = await _data.CreateEngine().DiagnoseAsync(8081, PortProtocol.Tcp, TestContext.Current.CancellationToken);
        var http = diagnosis with
        {
            Verdict = PortVerdict.OccupiedByHttpSys,
            SocketOwners = [Listener(4)],
            HttpSysRegistrations = [new(42, @"C:\services\Worker.exe", [], [])]
        };
        var entry = new TimelineEntry(http, _vm.Loc, false);
        Assert.Equal("Worker.exe (PID 42)", entry.Owner);
        var replaced = http with { HttpSysRegistrations = [new(43, "Worker.exe", [], [])] };
        Assert.False(entry.SameState(new TimelineEntry(replaced, _vm.Loc, false)));
    }

    [Fact]
    public async Task History_survives_stop_and_target_changes_but_unwatched_checks_are_excluded()
    {
        await _vm.CheckCommand.ExecuteAsync(null);
        Assert.False(_vm.HasTimeline);
        await StartAsync();
        _vm.SelectedProtocolIndex = 1;
        Assert.False(_vm.IsWatching);
        Assert.Empty(_vm.WatchStatusText);
        _data.SocketTable.Sockets = [Listener(42) with { Protocol = PortProtocol.Udp, State = TcpConnState.Unknown }];
        await _vm.CheckCommand.ExecuteAsync(null);
        Assert.Single(_vm.Timeline);
        await StartAsync();
        Assert.Equal(["8081/UDP", "8081/TCP"], _vm.Timeline.Select(e => e.Target.Label));
        Assert.Contains("PID 42", _vm.Timeline[0].Owner);
        Assert.All(_vm.Timeline, row => Assert.True(row.IsInitial));
        _vm.PortValue = 8082;
        Assert.False(_vm.IsWatching);
        Assert.Empty(_toast.Messages);
        _vm.Loc.Language = AppLanguage.Persian;
        Assert.Equal("تاریخچهٔ تغییرات (2)", _vm.TimelineHeader);
        Assert.Equal("آزاد", _vm.Timeline[1].Status);
        _vm.ClearTimelineCommand.Execute(null);
        Assert.False(_vm.HasTimeline);
    }

    [Fact]
    public async Task Clear_keeps_watch_active_without_replaying_the_last_reading()
    {
        await StartAsync();
        _vm.ClearTimelineCommand.Execute(null);
        await _vm.CheckCommand.ExecuteAsync(null);
        Assert.True(_vm.IsWatching);
        Assert.Empty(_vm.Timeline);
        _data.SocketTable.Sockets = [Listener(42)];
        await _vm.CheckCommand.ExecuteAsync(null);
        Assert.False(Assert.Single(_vm.Timeline).IsInitial);
        Assert.Single(_toast.Messages);
    }

    [Fact]
    public async Task History_is_bounded_and_discards_the_oldest_entries()
    {
        await StartAsync();
        for (int pid = 100; pid <= 201; pid++)
        {
            _data.SocketTable.Sockets = [Listener(pid)];
            await _vm.CheckCommand.ExecuteAsync(null);
        }

        Assert.Equal(100, _vm.Timeline.Length);
        Assert.Contains("PID 201", _vm.Timeline[0].Owner);
        Assert.Contains("PID 102", _vm.Timeline[^1].Owner);
    }

    private sealed class Toast : IToastService
    {
        public List<string> Messages { get; } = [];
        public void Show(string title, string body) => Messages.Add(body);
    }
}
