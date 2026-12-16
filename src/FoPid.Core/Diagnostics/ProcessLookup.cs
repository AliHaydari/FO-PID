using FoPid.Core.Model;
using FoPid.Core.Native;
using FoPid.Core.Providers;
using Microsoft.Win32.SafeHandles;

namespace FoPid.Core.Diagnostics;

public sealed record ProcessLookupResult(ProcessInfo Process, IReadOnlyList<SocketOwner> Sockets)
{
    public ProcessLookupResult? Parent { get; init; }
    public bool ParentExited { get; init; }
    public ProcessLookupResult[] Children { get; init; } = [];
}

public sealed class ProcessLookup(IProcessInspector processes, ISocketTableProvider sockets)
{
    public ProcessLookupResult? Find(int pid)
    {
        // Hold the PID while reading both metadata and sockets. Without a handle the result is inspect-only.
        using var handle = new SafeProcessHandle(
            ProcessNative.OpenProcess(ProcessNative.ProcessQueryLimitedInformation, false, pid), ownsHandle: true);
        var process = processes.Get(pid);
        if (process.Name == ProcessInspector.ExitedName)
            return null;

        var family = processes.GetFamily(process)
            .Where(p => p.ProcessId > 0 && p.ProcessId != pid && p.Name != ProcessInspector.ExitedName).ToArray();
        var byPid = sockets.GetAll().ToLookup(s => s.ProcessId);
        var parent = family.FirstOrDefault(p => p.ProcessId == process.ParentProcessId && IsParent(p, process));
        return WithSockets(handle.IsInvalid ? process with { StartTime = null } : process, byPid) with
        {
            Parent = parent is null ? null : WithSockets(parent, byPid),
            Children = family.Where(p => p.ProcessId != process.ParentProcessId && IsParent(process, p))
                .OrderBy(p => p.ProcessId).Select(p => WithSockets(p, byPid)).ToArray()
        };
    }

    public ProcessLookupResult[] FindDotnet()
    {
        var hosts = processes.GetDotnetProcesses();
        return WithParents(hosts.Where(p => p.Name.Equals("dotnet", StringComparison.OrdinalIgnoreCase)),
            sockets.GetAll().ToLookup(s => s.ProcessId));
    }

    public ProcessLookupResult[] FindListeners()
    {
        var byPid = sockets.GetAll().Where(s => s.ProcessId > 0 && PortDiagnosticEngine.IsListener(s, s.Protocol))
            .ToLookup(s => s.ProcessId);
        var owners = processes.GetMany(byPid.Select(group => group.Key));
        return WithParents(owners.Where(p => p.Name != ProcessInspector.ExitedName), byPid);
    }

    private ProcessLookupResult[] WithParents(IEnumerable<ProcessInfo> processesToReview, ILookup<int, SocketOwner> byPid)
    {
        var hosts = processesToReview.ToDictionary(p => p.ProcessId);
        var parentIds = hosts.Values.Select(p => p.ParentProcessId.GetValueOrDefault())
            .Where(id => id > 0 && !hosts.ContainsKey(id)).Distinct().ToArray();
        var parents = processes.GetMany(parentIds).ToDictionary(p => p.ProcessId);

        return hosts.Values.OrderBy(p => p.ProcessId).Select(process =>
        {
            var row = WithSockets(process, byPid);
            if (process.ParentProcessId is not int id || id <= 0 || id == process.ProcessId)
                return row;

            var parent = hosts.GetValueOrDefault(id) ?? parents.GetValueOrDefault(id);
            // A missing or unreadable record alone is not evidence that the parent exited.
            if (parent is null)
                return row;
            if (parent.Name == ProcessInspector.ExitedName || !IsParent(parent, process))
                return row with { ParentExited = true };
            return parent.Name == "<unknown>" ? row : row with { Parent = WithSockets(parent, byPid) };
        }).ToArray();
    }

    // A recorded parent PID can be reused after the original parent exits.
    private static bool IsParent(ProcessInfo parent, ProcessInfo child) =>
        child.ParentProcessId == parent.ProcessId && !(parent.StartTime > child.StartTime);

    private static ProcessLookupResult WithSockets(ProcessInfo process, ILookup<int, SocketOwner> byPid) =>
        new(process, byPid[process.ProcessId].OrderBy(s => s.Protocol).ThenBy(s => s.LocalPort).ToArray());
}
