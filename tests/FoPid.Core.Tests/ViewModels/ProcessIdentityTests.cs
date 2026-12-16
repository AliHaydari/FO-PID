using FoPid.App.Localization;
using FoPid.App.ViewModels;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Fakes;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public class ProcessIdentityTests
{
    private readonly FakeProcessInspector _processes = new();
    private readonly FakeSocketTableProvider _sockets = new();
    private readonly PidLookupViewModel _vm;

    public ProcessIdentityTests() => _vm = new(new ProcessLookup(_processes, _sockets), null!, null!,
        new Localizer(new InMemorySettingsStore()));

    [Theory]
    [InlineData("dotnet", @"""C:\Program Files\dotnet\dotnet.exe"" ""C:\My App\Web.Api.dll"" --token hidden", @"C:\My App\Web.Api.dll")]
    [InlineData("DOTNET.EXE", "dotnet exec --depsfile a.json --runtimeconfig b.json Worker.DLL another.dll", "Worker.DLL")]
    [InlineData("dotnet", "dotnet run --project \"My Site/Web.csproj\" -- --project decoy", "My Site/Web.csproj")]
    [InlineData("dotnet", "dotnet watch --project=\"My Site\" run", "My Site")]
    [InlineData("dotnet", @"dotnet run -p .\Api\", @".\Api")]
    [InlineData("dotnet", "dotnet test Tests.csproj", "Tests.csproj")]
    [InlineData("dotnet", "dotnet build Tools.sln", "Tools.sln")]
    [InlineData("dotnet", "dotnet dnx --yes Example.Tool@2.0.0 --key hidden", "Example.Tool@2.0.0")]
    [InlineData("node", @"node C:\app\server.js --key hidden", @"C:\app\server.js")]
    public async Task Identifies_only_the_launch_target(string host, string command, string target)
    {
        _processes.Processes[42] = _processes.Get(42) with { Name = host, CommandLine = command };
        await _vm.OpenProcessCommand.ExecuteAsync(42);
        Assert.Equal($"{Path.GetFileName(target)} · {host} (PID 42)", _vm.Heading);
        Assert.Equal(target, _vm.Details.Single(d => d.Label == _vm.Loc["PidLookup.Target"]).Value);
        Assert.DoesNotContain("hidden", Assert.Single(_vm.Tree).Title);
    }

    [Theory]
    [InlineData("dotnet", null, "dotnet")]
    [InlineData("dotnet", "dotnet", "dotnet")]
    [InlineData("dotnet", "dotnet exec --depsfile file.dll", "dotnet")]
    [InlineData("dotnet", "dotnet run -- --project hidden.csproj", "dotnet run")]
    [InlineData("dotnet", "dotnet run --project", "dotnet run")]
    [InlineData("dotnet", "dotnet run --project token=***", "dotnet run")]
    [InlineData("dotnet", "dotnet --password hidden.dll", "dotnet")]
    [InlineData("dotnet", "dotnet dnx --source hidden", "dotnet dnx")]
    [InlineData("dotnet.other", "dotnet.other hidden.dll", "dotnet.other")]
    [InlineData("node", "node -e hello.js", "node")]
    [InlineData("custom", "custom dotnet hidden.dll", "custom")]
    public async Task Unknown_launches_never_promote_unrelated_arguments(string host, string? command, string expected)
    {
        _processes.Processes[42] = _processes.Get(42) with { Name = host, CommandLine = command };
        await _vm.OpenProcessCommand.ExecuteAsync(42);
        Assert.Equal($"{expected} (PID 42)", _vm.Heading);
        Assert.DoesNotContain(_vm.Details, d => d.Label == _vm.Loc["PidLookup.Target"]);
    }

    [Fact]
    public async Task Hosts_include_background_jobs_and_group_listeners_without_showing_client_ports()
    {
        _processes.Processes[42] = _processes.Get(42) with { Name = "dotnet", CommandLine = @"dotnet C:\Shop\Api.dll --token hidden" };
        _processes.Processes[43] = _processes.Get(43) with { Name = "dotnet", CommandLine = "dotnet Jobs.dll", StartTime = new DateTime(2026, 1, 1) };
        _processes.Processes[44] = _processes.Get(44) with { Name = "dotnet-watch" };
        var listener = new SocketOwner(PortProtocol.Tcp, "127.0.0.1", 5000, null, 0, TcpConnState.Listen, 42, false);
        _sockets.Sockets = [listener, listener with { LocalAddress = "::1" },
            listener with { Protocol = PortProtocol.Udp, State = TcpConnState.Unknown },
            listener with { LocalPort = 9999, State = TcpConnState.Established }];

        await _vm.ListDotnetCommand.ExecuteAsync(null);

        Assert.Equal([42, 43], _vm.Hosts.Select(h => h.Pid));
        Assert.Equal("5000/TCP, 5000/UDP", _vm.Hosts[0].Summary);
        Assert.Equal(@"C:\Shop\Api.dll", _vm.Hosts[0].Target);
        Assert.Equal(_vm.Loc["PidLookup.NoListeners"], _vm.Hosts[1].Ports);
        _vm.HostFilter = "۵۰۰۰";
        Assert.Equal(42, Assert.Single(_vm.FilteredHosts).Pid);
        _vm.HostFilter = "shop";
        Assert.Equal(42, Assert.Single(_vm.FilteredHosts).Pid);
        _vm.HostFilter = "Jobs";
        Assert.Equal(43, Assert.Single(_vm.FilteredHosts).Pid);
        _vm.HostFilter = "hidden";
        Assert.Empty(_vm.FilteredHosts);
        Assert.Equal(_vm.Loc["PidLookup.NoMatch"], _vm.FilterNotice);
        _vm.HostFilter = "";
        Assert.Null(_vm.FilterNotice);
        Assert.Null(_vm.Result);
        await _vm.Hosts[0].OpenCommand.ExecuteAsync(42);
        Assert.Empty(_vm.Hosts);
        Assert.Equal(4, _vm.SocketRows.Length);
        Assert.Contains(_vm.SocketRows, s => s.Socket.Protocol == PortProtocol.Udp && s.Socket.LocalPort == 5000);
        _processes.Processes.Clear();
        await _vm.ListDotnetCommand.ExecuteAsync(null);
        Assert.Equal(_vm.Loc["PidLookup.NoDotnet"], _vm.StatusText);
        Assert.False(_vm.HasResult);
    }

    [Fact]
    public async Task Review_keeps_instances_together_and_distinguishes_full_paths_parents_and_listeners()
    {
        var start = DateTime.Now.AddDays(-2);
        _processes.Processes[40] = _processes.Get(40) with { Name = "devenv", StartTime = start.AddHours(-1) };
        _processes.Processes[41] = _processes.Get(41) with { Name = "<exited>" };
        var app = _processes.Get(42) with
        {
            Name = "dotnet", CommandLine = @"dotnet ""C:\My Shop\Orders.Api.dll"" --token hidden",
            StartTime = start, ParentProcessId = 41
        };
        _processes.Processes[42] = app;
        _processes.Processes[43] = app with
        {
            ProcessId = 43, CommandLine = @"dotnet exec ""c:/my shop/bin/../ORDERS.API.DLL""",
            ParentProcessId = 40, StartTime = start.AddHours(1)
        };
        _processes.Processes[44] = app with
        {
            ProcessId = 44, CommandLine = @"dotnet D:\Other\Orders.Api.dll", ParentProcessId = 40
        };
        _sockets.Sockets = [new(PortProtocol.Tcp, "127.0.0.1", 5000, null, 0, TcpConnState.Listen, 43, false)];

        await _vm.ListDotnetCommand.ExecuteAsync(null);

        Assert.Equal([43, 42, 44], _vm.Hosts.Select(h => h.Pid));
        var newer = _vm.Hosts[0];
        var older = _vm.Hosts[1];
        Assert.Equal("5000/TCP", newer.Ports);
        Assert.Equal("devenv (PID 40)", newer.ParentTitle);
        Assert.False(newer.IsOlder);
        Assert.False(newer.PossibleLeftover);
        Assert.Equal(2, older.InstanceCount);
        Assert.True(older.IsOlder);
        Assert.True(older.PossibleLeftover);
        Assert.Matches(@"^\d{2,}:\d\d:\d\d$", older.Uptime!);
        Assert.Contains("Original PID 41 exited", older.Context);
        Assert.Equal("2 instances of the same target · Older instance · Possible leftover", older.Finding);
        Assert.Contains("Older instance · Possible leftover", older.AccessibleName);
        Assert.DoesNotContain("hidden", older.AccessibleName);
        Assert.Null(_vm.Hosts[2].Finding);
        Assert.Equal("Possible duplicates (2)", _vm.DuplicatesLabel);
        Assert.Equal("Possible leftovers (1)", _vm.LeftoversLabel);

        _vm.ReviewFilterIndex = 1;
        Assert.Equal([43, 42], _vm.FilteredHosts.Select(h => h.Pid));
        _vm.HostFilter = "DEVENV";
        Assert.Equal(43, Assert.Single(_vm.FilteredHosts).Pid);
        _vm.ReviewFilterIndex = 2;
        Assert.Empty(_vm.FilteredHosts);
        Assert.NotNull(_vm.FilterNotice);
        _vm.HostFilter = "۴۱";
        Assert.Equal(42, Assert.Single(_vm.FilteredHosts).Pid);
        _vm.Loc.Language = AppLanguage.Persian;
        Assert.Contains("نمونهٔ قدیمی‌تر", older.Finding);
        Assert.Contains("مدت اجرا", older.Context);
        Assert.Contains("بدون پورت", older.Ports);
        Assert.Contains("باقی‌مانده", _vm.LeftoversLabel);

        _processes.Processes.Remove(42);
        await _vm.ListDotnetCommand.ExecuteAsync(null);
        Assert.Equal(0, _vm.ReviewFilterIndex);
        Assert.Empty(_vm.HostFilter);
        Assert.Equal(2, _vm.FilteredHosts.Length);
        Assert.All(_vm.Hosts, h => Assert.Null(h.Finding));
    }

    [Theory]
    [InlineData("dotnet Jobs.dll", @"dotnet .\Jobs.dll", true)]
    [InlineData("dotnet run --project src/Site.csproj", @"dotnet watch --project=src\site.csproj run", true)]
    [InlineData("dotnet Jobs.dll", @"dotnet C:\shop\Jobs.dll", false)]
    [InlineData("dotnet Different.dll Jobs.dll", "dotnet Jobs.dll", false)]
    [InlineData("dotnet run", "dotnet run", false)]
    [InlineData(null, null, false)]
    public async Task Relative_paths_are_only_hints_and_unknown_hosts_never_match(
        string? commandA, string? commandB, bool possibleMatch)
    {
        var host = _processes.Get(42) with { Name = "dotnet", ExecutablePath = @"C:\dotnet\dotnet.exe" };
        _processes.Processes[42] = host with { CommandLine = commandA };
        _processes.Processes[43] = host with { ProcessId = 43, CommandLine = commandB };
        await _vm.ListDotnetCommand.ExecuteAsync(null);
        Assert.Equal(2, _vm.Hosts.Length);
        Assert.All(_vm.Hosts, row =>
        {
            Assert.Equal(possibleMatch, row.IsDuplicate);
            Assert.Equal(possibleMatch ? "2 matching relative paths · full path unknown" : null, row.Finding);
            Assert.False(row.PossibleLeftover);
            Assert.False(row.IsOlder);
        });
    }

    [Theory]
    [InlineData("dotnet build Api.csproj")]
    [InlineData("dotnet test Api.csproj")]
    [InlineData("dotnet exec MSBuild.dll")]
    [InlineData("dotnet VBCSCompiler.dll")]
    [InlineData(@"dotnet C:\ProgramFiles\dotnet\sdk\10\tool.dll")]
    [InlineData("dotnet dnx Example.Tool")]
    public async Task Build_and_tool_processes_stay_visible_without_review_flags(string command)
    {
        _processes.Processes[40] = _processes.Get(40) with { Name = "<exited>" };
        foreach (var pid in new[] { 41, 42 })
            _processes.Processes[pid] = _processes.Get(pid) with
            {
                Name = "dotnet", CommandLine = command, ParentProcessId = 40, StartTime = DateTime.Now.AddDays(-1)
            };
        await _vm.ListDotnetCommand.ExecuteAsync(null);
        Assert.Equal(2, _vm.Hosts.Length);
        Assert.All(_vm.Hosts, h => Assert.Null(h.Finding));
    }

    [Fact]
    public async Task A_watcher_and_its_direct_child_are_one_launch_and_unknown_parent_data_is_not_an_exit()
    {
        var launcher = _processes.Get(41) with
        {
            Name = "dotnet", CommandLine = @"dotnet watch --project C:\Orders\App.csproj",
            ParentProcessId = 40, StartTime = DateTime.Now.AddDays(-20)
        };
        _processes.Processes[41] = launcher;
        _processes.Processes[42] = launcher with
        {
            ProcessId = 42, CommandLine = @"dotnet run --project C:\Orders\App.csproj",
            ParentProcessId = 41, StartTime = launcher.StartTime!.Value.AddHours(1)
        };
        await _vm.ListDotnetCommand.ExecuteAsync(null);
        Assert.All(_vm.Hosts, h => Assert.Null(h.Finding));
        Assert.Contains("PID 40 · Unavailable", _vm.Hosts.Single(h => h.Pid == 41).Context);
        Assert.Contains("App.csproj", _vm.Hosts.Single(h => h.Pid == 42).ParentTitle);
    }

    [Fact]
    public async Task Reused_parent_pid_flags_the_old_launch_without_naming_the_replacement()
    {
        _processes.Processes[40] = _processes.Get(40) with { Name = "replacement", StartTime = DateTime.Now };
        _processes.Processes[41] = _processes.Get(41) with
        {
            Name = "dotnet", CommandLine = "dotnet Worker.dll", ParentProcessId = 40, StartTime = DateTime.Now.AddHours(-1)
        };
        await _vm.ListDotnetCommand.ExecuteAsync(null);
        var row = Assert.Single(_vm.Hosts);
        Assert.Equal("Possible leftover", row.Finding);
        Assert.Null(row.ParentTitle);
        Assert.DoesNotContain("replacement", row.AccessibleName);
    }

    [Fact]
    public async Task Switching_lists_updates_counts_and_does_not_count_a_child_of_a_non_listening_launcher()
    {
        var host = _processes.Get(41) with { Name = "dotnet", CommandLine = "dotnet Worker.dll" };
        _processes.Processes[41] = host;
        var app = _processes.Get(42) with { Name = "app", ExecutablePath = @"C:\Demo\app.exe" };
        _processes.Processes[42] = app;
        _processes.Processes[43] = app with { ProcessId = 43, ParentProcessId = 42 };
        _processes.Processes[44] = app with { ProcessId = 44 };
        _sockets.Sockets = [
            new(PortProtocol.Tcp, "127.0.0.1", 5001, null, 0, TcpConnState.Listen, 43, false),
            new(PortProtocol.Tcp, "127.0.0.1", 5002, null, 0, TcpConnState.Listen, 44, false)
        ];
        await _vm.ListDotnetCommand.ExecuteAsync(null);
        Assert.Equal("All dotnet (1)", _vm.AllHostsLabel);
        _vm.ReviewFilterIndex = 2;
        await _vm.ListListenersCommand.ExecuteAsync(null);
        Assert.Equal("All port owners (2)", _vm.AllHostsLabel);
        Assert.Equal("Possible duplicates (0)", _vm.DuplicatesLabel);
        Assert.Equal(0, _vm.ReviewFilterIndex);
        Assert.Equal([43, 44], _vm.FilteredHosts.Select(h => h.Pid));
        Assert.Equal("app (PID 42)", _vm.Hosts[0].ParentTitle);
        await _vm.ListDotnetCommand.ExecuteAsync(null);
        Assert.Equal("All dotnet (1)", _vm.AllHostsLabel);
    }

    [Fact]
    public async Task Listener_review_uses_script_or_executable_paths_and_skips_protected_processes_and_services()
    {
        _processes.Processes[40] = _processes.Get(40) with { Name = "<exited>" };
        var node = _processes.Get(41) with { Name = "node", CommandLine = @"node C:\App\api.js", StartTime = DateTime.Now.AddHours(-1) };
        var app = _processes.Get(43) with { Name = "server", ExecutablePath = @"C:\Server\server.exe", ParentProcessId = 40, StartTime = node.StartTime };
        _processes.Processes[41] = node;
        _processes.Processes[42] = node with { ProcessId = 42 };
        _processes.Processes[43] = app;
        _processes.Processes[44] = app with { ProcessId = 44 };
        _processes.Processes[45] = app with { ProcessId = 45, IsProtected = true };
        _processes.Processes[46] = app with { ProcessId = 46, Services = [new("db", "DB", "Running", 46, true, "Auto")] };
        _processes.Processes[47] = app with { ProcessId = 47, ExecutablePath = @"D:\server.exe", StartTime = null };
        _sockets.Sockets = Enumerable.Range(41, 7).Select(pid =>
            new SocketOwner(PortProtocol.Tcp, "127.0.0.1", 5000 + pid, null, 0, TcpConnState.Listen, pid, false)).ToArray();

        await _vm.ListListenersCommand.ExecuteAsync(null);
        Assert.Equal(7, _vm.Hosts.Length);
        _vm.ReviewFilterIndex = 1;
        Assert.Equal([41, 42, 43, 44], _vm.FilteredHosts.Select(h => h.Pid));
        _vm.ReviewFilterIndex = 2;
        Assert.Equal([43, 44], _vm.FilteredHosts.Select(h => h.Pid));
        Assert.All(_vm.FilteredHosts, h => Assert.Equal(app.ExecutablePath, h.Target));
        await _vm.FilteredHosts[0].OpenCommand.ExecuteAsync(43);
        Assert.Equal("43", _vm.PidText);
        Assert.Empty(_vm.Hosts);
        _sockets.Sockets = [];
        await _vm.ListListenersCommand.ExecuteAsync(null);
        Assert.Equal(_vm.Loc["PidLookup.NoOwners"], _vm.StatusText);
    }

    [Theory]
    [InlineData("python", @"python C:\One\api.py", @"python C:\Two\api.py", false)]
    [InlineData("PYTHON.EXE", @"python -u ""C:\My App\api.py""", @"python ""C:\My App\worker.py""", false)]
    [InlineData("py", @"py -3 C:\App\api.py", @"py C:\App\api.py", true)]
    [InlineData("python", @"python -u ""C:\My App\api.py""", @"python ""c:/my app/API.py"" --port 5001", true)]
    [InlineData("python3.12", @"python3.12 C:\App\api.py", @"python3.12 C:\Other\api.py", false)]
    [InlineData("pythonw", @"pythonw C:\App\ui.pyw", @"pythonw C:\App\ui.pyw", true)]
    [InlineData("python", "python -m http.server", "python -m another", false)]
    [InlineData("python", "python -c example.py", "python -c example.py", false)]
    [InlineData("python", null, null, false)]
    public async Task Python_review_requires_matching_entry_scripts(string host, string? first, string? second, bool duplicate)
    {
        var app = _processes.Get(41) with { Name = host, ExecutablePath = @"C:\Python\python.exe", CommandLine = first };
        _processes.Processes[41] = app;
        _processes.Processes[42] = app with { ProcessId = 42, CommandLine = second };
        _sockets.Sockets = [
            new(PortProtocol.Tcp, "127.0.0.1", 5001, null, 0, TcpConnState.Listen, 41, false),
            new(PortProtocol.Tcp, "127.0.0.1", 5002, null, 0, TcpConnState.Listen, 42, false)
        ];

        await _vm.ListListenersCommand.ExecuteAsync(null);

        Assert.Equal(2, _vm.Hosts.Length);
        Assert.All(_vm.Hosts, row => Assert.Equal(duplicate, row.IsDuplicate));
        _vm.ReviewFilterIndex = 1;
        Assert.Equal(duplicate ? 2 : 0, _vm.FilteredHosts.Length);
        Assert.All(_vm.FilteredHosts, row => Assert.NotEqual(app.ExecutablePath, row.Target));
    }

    [Theory]
    [InlineData(PortProtocol.Tcp)]
    [InlineData(PortProtocol.Udp)]
    public async Task Snapshot_marks_both_owners_when_the_same_pid_and_socket_are_reused(PortProtocol protocol)
    {
        var vm = new AllPortsViewModel(_sockets, _processes, null!, new InMemorySettingsStore(), null!, null!, _vm.Loc);
        var original = _processes.Get(42) with { Name = "dotnet", CommandLine = "dotnet Old.dll", StartTime = new DateTime(2026, 1, 1) };
        _processes.Processes[42] = original;
        _sockets.Sockets = [new(protocol, "127.0.0.1", 5000, null, 0, TcpConnState.Listen, 42, false)];
        await vm.LoadSocketsAsync();
        vm.TakeSnapshotCommand.Execute(null);
        vm.ShowChanges = true;
        Assert.Empty(vm.FilteredRows);

        _processes.Processes[42] = original with { StartTime = null };
        await vm.LoadSocketsAsync();
        Assert.Empty(vm.FilteredRows);

        _processes.Processes[42] = original with { CommandLine = "dotnet New.dll", StartTime = original.StartTime!.Value.AddSeconds(1) };
        await vm.LoadSocketsAsync();
        Assert.Equal(2, vm.FilteredRows.Count);
        var gone = vm.FilteredRows.Single(r => r.IsGone);
        Assert.Equal("Old.dll · dotnet", gone.DisplayName);
        var current = vm.FilteredRows.Single(r => r.IsNew);
        Assert.Equal("New.dll · dotnet", current.DisplayName);
        Assert.True(vm.EndTaskCommand.CanExecute(current));
        Assert.False(vm.EndTaskCommand.CanExecute(gone));
        await vm.EndTaskCommand.ExecuteAsync(gone);
        vm.TakeSnapshotCommand.Execute(null);
        Assert.Empty(vm.FilteredRows);
    }

    [Fact]
    public async Task Tree_links_parent_and_direct_children_and_follows_the_selected_process()
    {
        _processes.Processes[41] = _processes.Get(41) with { Name = "devenv" };
        _processes.Processes[42] = _processes.Get(42) with { Name = "dotnet", ParentProcessId = 41 };
        _processes.Processes[43] = _processes.Get(43) with { Name = "dotnet", CommandLine = "dotnet Worker.dll", ParentProcessId = 42 };
        _processes.Processes[44] = _processes.Get(44) with { Name = "child", ParentProcessId = 43 };
        _sockets.Sockets = [new(PortProtocol.Tcp, "127.0.0.1", 7000, null, 0, TcpConnState.Listen, 43, false)];
        await _vm.OpenProcessCommand.ExecuteAsync(42);

        var tree = _vm.Tree;
        Assert.Equal([41, 42, 43], tree.Select(r => r.Pid));
        Assert.False(tree[1].CanOpen);
        Assert.Contains("Worker.dll", tree[2].Title);
        Assert.Equal("7000/TCP", tree[2].Summary);
        await tree[2].OpenCommand.ExecuteAsync(tree[2].Pid);
        Assert.Equal("43", _vm.PidText);
        Assert.Equal([42, 43, 44], _vm.Tree.Select(r => r.Pid));
        Assert.Equal(7000, Assert.Single(_vm.SocketRows).Socket.LocalPort);
    }
}
