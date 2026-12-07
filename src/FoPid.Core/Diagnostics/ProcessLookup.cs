using FoPid.Core.Model;
using FoPid.Core.Native;
using FoPid.Core.Providers;
using Microsoft.Win32.SafeHandles;

namespace FoPid.Core.Diagnostics;

public sealed record ProcessLookupResult(ProcessInfo Process, IReadOnlyList<SocketOwner> Sockets);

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

        var ownedSockets = sockets.GetAll()
            .Where(socket => socket.ProcessId == pid)
            .OrderBy(socket => socket.Protocol)
            .ThenBy(socket => socket.LocalPort)
            .ToArray();
        return new(handle.IsInvalid ? process with { StartTime = null } : process, ownedSockets);
    }
}
