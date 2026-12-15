using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Fakes;
using Xunit;

namespace FoPid.Core.Tests.Diagnostics;

public sealed class ProcessLookupTests
{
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
