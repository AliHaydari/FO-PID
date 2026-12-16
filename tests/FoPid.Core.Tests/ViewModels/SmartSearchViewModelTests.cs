using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Diagnostics;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class SmartSearchViewModelTests
{
    private readonly DiagnosticTestHarness _data = new();
    private readonly InMemorySettingsStore _settings = new();
    private readonly PidLookupViewModel _pid;
    private readonly AllPortsViewModel _all;
    private readonly RangeScanViewModel _range;
    private readonly PortCheckViewModel _check;
    private readonly SmartSearchViewModel _search;
    private readonly List<string> _pages = [];

    public SmartSearchViewModelTests()
    {
        var loc = new Localizer(_settings);
        _pid = new(new ProcessLookup(_data.ProcessInspector, _data.SocketTable), null!, null!, loc);
        var shell = new ShellViewModel(loc, null!, null!, new(), _settings, null!, null!, _pid);
        shell.RequestNavSelection += _pages.Add;
        _all = new(_data.SocketTable, _data.ProcessInspector, null!, _settings, null!, shell, loc);
        _range = new(_data.SocketTable, _data.Exclusions, _data.Probe, shell, loc);
        var lists = new EmptyPortLists();
        _check = new(_data.CreateEngine(), null!, lists, _settings, null!, loc, null!, lists, null!, shell);
        _search = new(shell, _check, _all, _range);
    }

    private Task Submit(string text)
    {
        _search.Query = text;
        return _search.SearchCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Url_checks_only_the_local_tcp_port_and_discards_the_pasted_text()
    {
        _check.SelectedProtocolIndex = 1;
        await Submit("https://localhost:7443/path?token=example");

        Assert.Equal("PortCheck", Assert.Single(_pages));
        Assert.Equal(7443, _check.Diagnosis?.Port);
        Assert.Equal(PortProtocol.Tcp, _check.Diagnosis?.Protocol);
        Assert.Equal("7443", _search.Query);
    }

    [Fact]
    public async Task Docker_udp_mapping_checks_the_published_windows_port()
    {
        await Submit("0.0.0.0:5353->53/udp, [::]:5353->53/udp");

        Assert.Equal("PortCheck", Assert.Single(_pages));
        Assert.Equal(5353, _check.Diagnosis?.Port);
        Assert.Equal(PortProtocol.Udp, _check.Diagnosis?.Protocol);
        Assert.Equal("5353/udp", _search.Query);
    }

    [Fact]
    public async Task Pid_opens_the_existing_lookup_and_runs_it()
    {
        await Submit($"pid:{Environment.ProcessId}");
        Assert.Equal("PidLookup", Assert.Single(_pages));
        Assert.Equal(Environment.ProcessId, _pid.Result?.Process.ProcessId);
    }

    [Fact]
    public async Task Process_search_shows_matching_sockets_despite_old_filters()
    {
        _all.ShowChanges = true;
        _all.ListeningOnly = true;
        _all.ProtocolFilterIndex = 2;
        _data.ProcessInspector.Processes[42] = _data.ProcessInspector.Get(42) with { Name = "dotnet" };
        _data.ProcessInspector.Processes[43] = _data.ProcessInspector.Get(43) with { Name = "dotnet-watch" };
        _data.SocketTable.Sockets = [
            new(PortProtocol.Tcp, "127.0.0.1", 5001, "127.0.0.1", 5000, TcpConnState.Established, 42, false),
            new(PortProtocol.Udp, "127.0.0.1", 53, null, 0, TcpConnState.Listen, 43, false)
        ];

        await Submit("DOTNET.exe");

        Assert.Equal("AllPorts", Assert.Single(_pages));
        Assert.False(_all.ShowChanges);
        Assert.Equal(42, Assert.Single(_all.FilteredRows).Pid);
    }

    [Fact]
    public async Task Hosted_apps_are_searchable_by_project_and_keep_the_real_process_name_after_refresh()
    {
        var api = _data.ProcessInspector.Get(42) with { Name = "dotnet", CommandLine = "dotnet Shop.Api.dll --key private" };
        _data.ProcessInspector.Processes[42] = api;
        _data.ProcessInspector.Processes[43] = api with { ProcessId = 43, CommandLine = "dotnet Other.dll" };
        _data.SocketTable.Sockets = [
            new(PortProtocol.Tcp, "127.0.0.1", 5001, null, 0, TcpConnState.Listen, 42, false),
            new(PortProtocol.Tcp, "127.0.0.1", 5002, null, 0, TcpConnState.Listen, 43, false)
        ];

        await Submit("shop.api");
        var match = Assert.Single(_all.FilteredRows);
        Assert.Equal("dotnet", match.ProcessName);
        Assert.Equal("Shop.Api.dll · dotnet", match.DisplayName);
        Assert.Equal("Shop.Api.dll", match.ProcessTip);
        await Submit("dotnet.exe");
        Assert.Equal(2, _all.FilteredRows.Count);
        _data.ProcessInspector.Processes[42] = api with { CommandLine = "dotnet Admin.dll" };
        await _all.RefreshCommand.ExecuteAsync(null);
        Assert.Contains(_all.FilteredRows, r => r.Pid == 42 && r.DisplayName == "Admin.dll · dotnet");
        await Submit("private");
        Assert.Empty(_all.FilteredRows);
    }

    [Fact]
    public async Task Range_starts_a_quick_scan_and_respects_protocol()
    {
        _range.DeepProbe = true;
        _range.ShowOnlyProblems = false;
        await Submit("۹۰۰۰-۹۰۰۲/udp");

        Assert.Equal("RangeScan", Assert.Single(_pages));
        Assert.False(_range.DeepProbe);
        Assert.Equal(PortProtocol.Udp, _range.SelectedProtocol);
        Assert.Equal([9000, 9001, 9002], _range.Results.Select(r => r.Port));
    }

    [Fact]
    public async Task Hosted_dll_with_spaces_can_be_found_by_its_displayed_file_name()
    {
        _data.ProcessInspector.Processes[42] = _data.ProcessInspector.Get(42) with
        {
            Name = "dotnet", CommandLine = "dotnet \"C:\\sites\\My Api.dll\""
        };
        _data.SocketTable.Sockets = [
            new(PortProtocol.Tcp, "127.0.0.1", 5001, null, 0, TcpConnState.Listen, 42, false)
        ];

        await Submit("my api.DLL");

        Assert.Equal("AllPorts", Assert.Single(_pages));
        Assert.Equal("My Api.dll · dotnet", Assert.Single(_all.FilteredRows).DisplayName);
    }

    [Fact]
    public async Task Batch_shows_each_shared_owner_once_in_pid_order_even_after_socket_reordering()
    {
        var a = new SocketOwner(PortProtocol.Udp, "0.0.0.0", 5353, null, 0, TcpConnState.Unknown, 42, false);
        var b = a with { ProcessId = 43 };
        _data.ProcessInspector.Processes[42] = _data.ProcessInspector.Get(42) with
        {
            Name = "dotnet", CommandLine = "dotnet Demo.dll"
        };
        _data.ProcessInspector.Processes[43] = _data.ProcessInspector.Get(43) with { Name = "other" };
        _data.SocketTable.Sockets = [b, a, b with { LocalAddress = "::", IsIPv6 = true }];

        const string expected = "Demo.dll · dotnet (PID 42) · other (PID 43)";
        await Submit("5353/udp, 8080");
        Assert.Equal(expected, _search.Results[0].Owner);
        _data.SocketTable.Sockets = [a, b];
        await Submit("5353/udp, 8080");
        Assert.Equal(expected, _search.Results[0].Owner);
    }

    [Fact]
    public async Task Temporary_batch_opens_a_result_without_overwriting_profiles()
    {
        var profile = new ProjectProfile { Name = "Saved" };
        _check.SelectedProfile = profile;
        await Submit("8080, 53/udp, 8080");
        Assert.Empty(_pages);
        Assert.Equal(["8080/TCP", "53/UDP"], _search.Results.Select(row => row.Label));
        Assert.Equal("8080/TCP · Free", _search.Results[0].ToString());
        Assert.Same(profile, _check.SelectedProfile);
        Assert.Empty(_check.ProfileResults);

        await _search.OpenResultCommand.ExecuteAsync(_search.Results[1]);
        Assert.Equal("PortCheck", Assert.Single(_pages));
        Assert.Empty(_search.Results);
        Assert.Equal(53, _check.Diagnosis?.Port);
        Assert.Equal(PortProtocol.Udp, _check.Diagnosis?.Protocol);
    }

    [Fact]
    public async Task Invalid_input_shows_a_localized_error_and_leaves_existing_target_alone()
    {
        _check.Loc.Language = AppLanguage.Persian;
        await Submit("8080, 70000");
        Assert.Empty(_pages);
        Assert.Null(_check.Diagnosis);
        Assert.Contains("پورت", _search.Error);
        _search.Query = "8080";
        Assert.Null(_search.Error);
    }

    [Fact]
    public async Task Editing_a_query_clears_the_previous_batch()
    {
        await Submit("80,443");
        Assert.True(_search.HasResults);
        _search.Query = "pid:123";
        Assert.Empty(_search.Results);
        Assert.False(_search.HasResults);
    }

    [Fact]
    public async Task Range_failure_is_reported_and_the_next_query_can_run()
    {
        _data.Exclusions.ThrowOnGet = new InvalidOperationException();
        await Submit("9000-9003");
        Assert.Equal(_check.Loc["SmartSearch.Failed"], _search.Error);
        _data.Exclusions.ThrowOnGet = null;
        await Submit("8080");
        Assert.Null(_search.Error);
        Assert.Equal(8080, _check.Diagnosis?.Port);
    }

    [Fact]
    public async Task Busy_range_is_not_overwritten()
    {
        _range.IsScanning = true;
        await Submit("9000-9010");
        Assert.Empty(_pages);
        Assert.Equal(1000, _range.FromPort);
        Assert.Equal(_check.Loc["SmartSearch.Busy"], _search.Error);
    }
}
