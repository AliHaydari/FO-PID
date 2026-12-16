using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Model;
using FoPid.Core.Tests.Diagnostics;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class CompactModeTests
{
    private readonly DiagnosticTestHarness _data = new();
    private readonly InMemorySettingsStore _settings = new();
    private readonly ShellViewModel _shell;
    private readonly PortCheckViewModel _check;
    private readonly List<string> _pages = [];

    public CompactModeTests()
    {
        var loc = new Localizer(_settings);
        var lists = new EmptyPortLists();
        _shell = new(loc, null!, null!, new(), _settings, null!, null!, new(null!, null!, null!, loc));
        _shell.RequestNavSelection += _pages.Add;
        _check = new(_data.CreateEngine(), null!, lists, _settings, null!, loc, null!, lists, null!, _shell);
    }

    private void Toggle() => _shell.ToggleCompactCommand.Execute(null);

    [Fact]
    public void Pin_is_limited_to_compact_mode_and_exiting_keeps_the_previous_page()
    {
        Assert.True(_shell.IsFullMode);
        _shell.IsPinned = true;
        Assert.False(_shell.IsPinned);
        Toggle();
        Assert.True(_shell.IsCompact);
        Assert.False(_shell.IsFullMode);
        _shell.IsPinned = true;
        Assert.True(_shell.IsPinned);

        Toggle();
        Assert.True(_shell.IsFullMode);
        Assert.False(_shell.IsPinned);
        Assert.Empty(_pages);
        Toggle();
        Assert.False(_shell.IsPinned);
    }

    [Theory]
    [InlineData("AllPorts")]
    [InlineData("RangeScan")]
    [InlineData("PidLookup")]
    public void Navigation_restores_full_mode_before_requesting_the_page(string page)
    {
        Toggle();
        _shell.IsPinned = true;
        _shell.RequestNavSelection += _ =>
        {
            Assert.True(_shell.IsFullMode);
            Assert.False(_shell.IsPinned);
        };
        _shell.SelectPage(page);
        Assert.Equal(page, Assert.Single(_pages));
    }

    [Fact]
    public async Task Rechecking_after_navigation_keeps_recents_stable_and_reorders_in_one_update()
    {
        var first = new RecentCheck(8081, PortProtocol.Tcp);
        await _check.CheckRecentCommand.ExecuteAsync(first);
        var previous = _check.Recents;
        var updates = 0;
        _check.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(_check.Recents))
                updates++;
        };

        _shell.SelectPage("AllPorts");
        _shell.SelectPage("PortCheck");
        await _check.CheckCommand.ExecuteAsync(null);
        Assert.Same(previous, _check.Recents);
        Assert.Equal(0, updates);

        Toggle();
        var udp = new RecentCheck(8081, PortProtocol.Udp);
        await _check.CheckRecentCommand.ExecuteAsync(udp);
        Assert.Equal([first], previous);
        Assert.Equal([udp, first], _check.Recents);
        Toggle();
        await _check.CheckRecentCommand.ExecuteAsync(first);
        Assert.Equal([first, udp], _check.Recents);
        Assert.Equal(2, updates);
    }

    [Fact]
    public async Task Recent_checks_keep_the_eight_newest_unique_targets()
    {
        for (var port = 8000; port <= 8008; port++)
            await _check.CheckRecentCommand.ExecuteAsync(new RecentCheck(port, PortProtocol.Tcp));

        await _check.CheckRecentCommand.ExecuteAsync(new RecentCheck(8002, PortProtocol.Tcp));

        Assert.Equal([8002, 8008, 8007, 8006, 8005, 8004, 8003, 8001], _check.Recents.Select(r => r.Port));
    }

    [Fact]
    public async Task Details_reuse_the_checked_udp_result_and_owner_without_a_second_check()
    {
        _data.SocketTable.Sockets = [new(PortProtocol.Udp, "127.0.0.1", 5353, null, 0, TcpConnState.Unknown, 42, false)];
        _data.ProcessInspector.Processes[42] = _data.ProcessInspector.Get(42) with { Name = "dotnet", CommandLine = "dotnet Dns.Worker.dll" };
        Toggle();
        _check.PortValue = 5353;
        _check.SelectedProtocolIndex = 1;
        await _check.CheckCommand.ExecuteAsync(null);
        var result = _check.Diagnosis;
        Assert.Equal(PortProtocol.Udp, result?.Protocol);
        Assert.Contains("Dns.Worker.dll", _check.CompactStatus);
        Assert.Contains("42", _check.CompactStatus);

        _shell.ShowPortDetailsCommand.Execute(null);
        Assert.Equal("PortCheck", Assert.Single(_pages));
        Assert.True(_shell.IsFullMode);
        Assert.Same(result, _check.Diagnosis);
        Assert.Equal(new RecentCheck(5353, PortProtocol.Udp), Assert.Single(_check.Recents));
        Toggle();
        Assert.Equal(_check.VerdictHeadline, _check.CompactStatus);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Compact_status_hides_the_old_verdict_for_a_new_target(bool changePort)
    {
        await _check.CheckCommand.ExecuteAsync(null);
        Toggle();
        Assert.Contains("8081", _check.CompactStatus);
        if (changePort)
            _check.PortValue = 9000;
        else
            _check.SelectedProtocolIndex = 1;

        Assert.False(_check.HasDiagnosis);
        Assert.Equal(_shell.Loc["Compact.Hint"], _check.CompactStatus);
        _check.IsChecking = true;
        Assert.Equal(_check.CheckingLabel, _check.CompactStatus);
    }

    [Fact]
    public async Task Shared_udp_port_counts_distinct_owners_regardless_of_socket_order()
    {
        Toggle();
        _check.SelectedProtocolIndex = 1;
        var first = new SocketOwner(PortProtocol.Udp, "127.0.0.1", 8081, null, 0, TcpConnState.Unknown, 42, false);
        var second = first with { ProcessId = 43 };
        _data.SocketTable.Sockets = [first, second, first with { LocalAddress = "::1" }];
        await _check.CheckCommand.ExecuteAsync(null);
        Assert.Equal("Port 8081 is in use by 2 processes", _check.CompactStatus);
        _data.SocketTable.Sockets = [second, first];
        await _check.CheckCommand.ExecuteAsync(null);
        Assert.Equal("Port 8081 is in use by 2 processes", _check.CompactStatus);
        _shell.Loc.Language = AppLanguage.Persian;
        Assert.Equal("پورت 8081 در اختیار 2 پردازه است", _check.CompactStatus);
    }

    [Fact]
    public async Task Compact_summary_shows_the_listener_instead_of_an_established_client()
    {
        var client = new SocketOwner(PortProtocol.Tcp, "127.0.0.1", 8081, "127.0.0.1", 443, TcpConnState.Established, 41, false);
        _data.SocketTable.Sockets = [client, client with { State = TcpConnState.Listen, ProcessId = 42 }];
        Toggle();
        await _check.CheckCommand.ExecuteAsync(null);
        Assert.Contains("PID 42", _check.CompactStatus);
        Assert.DoesNotContain("PID 41", _check.CompactStatus);
    }

    [Fact]
    public async Task Watch_and_timeline_continue_across_both_mode_changes()
    {
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _check.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(_check.WatchStatusText) && _check.HasTimeline)
                first.TrySetResult();
        };
        try
        {
            _check.IsWatching = true;
            await first.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            var baseline = Assert.Single(_check.Timeline);
            Toggle();
            Assert.True(_check.IsWatching);
            Assert.Equal(_check.VerdictHeadline, _check.CompactStatus);
            Toggle();
            Assert.True(_check.IsWatching);
            Assert.Same(baseline, Assert.Single(_check.Timeline));
        }
        finally
        {
            _check.IsWatching = false;
        }
    }

    [Fact]
    public void Switching_language_updates_the_compact_controls_hint_and_shortcut()
    {
        var settings = new SettingsViewModel(_shell.Loc, _settings, null!, null!, null!);
        Assert.Equal("Compact mode", _shell.CompactLabel);
        _shell.Loc.Language = AppLanguage.Persian;
        Assert.Equal("حالت فشرده", _shell.CompactLabel);
        Assert.Equal("حالت کامل", _shell.FullModeLabel);
        Assert.Contains("پورت", _check.CompactStatus);
        Assert.Contains(settings.Shortcuts, s => s.Keys == "Ctrl+M" && s.Description == _shell.CompactLabel);
    }
}
