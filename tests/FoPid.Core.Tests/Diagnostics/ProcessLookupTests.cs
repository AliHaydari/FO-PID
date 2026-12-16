using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Fakes;
using Xunit;

namespace FoPid.Core.Tests.Diagnostics;

public sealed class ProcessLookupTests
{
    [Fact]
    public void Dotnet_snapshot_distinguishes_exited_and_reused_parents_from_unavailable_metadata()
    {
        var processes = new FakeProcessInspector();
        var start = new DateTime(2025, 1, 1);
        foreach (var pid in new[] { 10, 11, 12, 13, 14 })
            processes.Processes[pid] = processes.Get(pid) with { Name = "dotnet", StartTime = start, ParentProcessId = pid + 10 };
        processes.Processes[20] = processes.Get(20) with { Name = "devenv", StartTime = start.AddMinutes(-1) };
        processes.Processes[21] = processes.Get(21) with { Name = "<exited>" };
        processes.Processes[22] = processes.Get(22) with { Name = "new-process", StartTime = start.AddMinutes(1) };
        processes.Processes[14] = processes.Get(14) with { ParentProcessId = 10 };

        var rows = new ProcessLookup(processes, new FakeSocketTableProvider()).FindDotnet();

        Assert.Equal([10, 11, 12, 13, 14], rows.Select(row => row.Process.ProcessId));
        Assert.Equal([false, true, true, false, false], rows.Select(row => row.ParentExited));
        Assert.Equal([20, null, null, null, 10], rows.Select(row => row.Parent?.Process.ProcessId));
    }

    [Fact]
    public void Listeners_snapshot_combines_bound_ports_by_pid_and_skips_clients_and_exited_owners()
    {
        var processes = new FakeProcessInspector();
        processes.Processes[10] = processes.Get(10) with { Name = "app", ParentProcessId = 11 };
        processes.Processes[11] = processes.Get(11) with { Name = "shell" };
        processes.Processes[12] = processes.Get(12) with { Name = "<exited>" };
        var listener = new SocketOwner(PortProtocol.Tcp, "127.0.0.1", 5000, null, 0, TcpConnState.Listen, 10, false);
        var udp = listener with { Protocol = PortProtocol.Udp, State = TcpConnState.Unknown };
        var client = listener with { State = TcpConnState.Established };
        var sockets = new FakeSocketTableProvider
        {
            Sockets = [listener, client, udp, client with { ProcessId = 11 }, listener with { ProcessId = 12 },
                listener with { ProcessId = 0 }]
        };

        var row = Assert.Single(new ProcessLookup(processes, sockets).FindListeners());

        Assert.Equal(10, row.Process.ProcessId);
        Assert.Equal(11, row.Parent?.Process.ProcessId);
        Assert.Equal([listener, udp], row.Sockets);
    }

    [Fact]
    public void Tree_excludes_reused_parent_and_child_pids_and_exited_processes()
    {
        var processes = new FakeProcessInspector();
        var started = new DateTime(2026, 1, 1);
        processes.Processes[40] = processes.Get(40) with { StartTime = started.AddMinutes(1) };
        processes.Processes[41] = processes.Get(41) with { ParentProcessId = 40, StartTime = started };
        processes.Processes[42] = processes.Get(42) with { ParentProcessId = 41, StartTime = started.AddMinutes(-1) };
        processes.Processes[43] = processes.Get(43) with { ParentProcessId = 41, Name = "<exited>" };
        processes.Processes[44] = processes.Get(44) with { ParentProcessId = 41, StartTime = started.AddMinutes(2) };
        var result = new ProcessLookup(processes, new FakeSocketTableProvider()).Find(41);

        Assert.NotNull(result);
        Assert.Null(result.Parent);
        Assert.Equal(44, Assert.Single(result.Children).Process.ProcessId);
    }

    [Fact]
    public void Find_includes_only_sockets_owned_by_the_requested_pid()
    {
        const int pid = 5678;
        var processes = new FakeProcessInspector();
        var process = processes.Get(pid) with
        {
            Name = "worker",
            ExecutablePath = @"C:\Example\worker.exe",
            Services = [new("worker", "Example worker", "Running", pid, true, "Auto")],
        };
        processes.Processes[pid] = process;
        var listener = new SocketOwner(PortProtocol.Tcp, "127.0.0.1", 8000, null, 0, TcpConnState.Listen, pid, false);
        var connection = new SocketOwner(PortProtocol.Tcp, "::1", 8001, "::1", 443, TcpConnState.Established, pid, true);
        var udp = new SocketOwner(PortProtocol.Udp, "::", 8002, null, 0, TcpConnState.Listen, pid, true);
        var sockets = new FakeSocketTableProvider
        {
            Sockets = [listener, connection, udp, listener with { ProcessId = pid + 1 }],
        };

        var result = new ProcessLookup(processes, sockets).Find(pid);

        Assert.NotNull(result);
        Assert.Equal(process, result.Process);
        Assert.Equal(new[] { listener, connection, udp }, result.Sockets);
    }

    [Fact]
    public void Find_distinguishes_an_exited_pid_from_a_live_process_with_no_sockets()
    {
        var processes = new FakeProcessInspector();
        processes.Processes[41] = processes.Get(41) with { Name = "<exited>" };
        processes.Processes[42] = processes.Get(42) with { Name = "background-worker" };
        var lookup = new ProcessLookup(processes, new FakeSocketTableProvider());

        Assert.Null(lookup.Find(41));
        var result = lookup.Find(42);
        Assert.NotNull(result);
        Assert.Equal("background-worker", result.Process.Name);
        Assert.Empty(result.Sockets);
    }
}
