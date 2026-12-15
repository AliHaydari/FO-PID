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
