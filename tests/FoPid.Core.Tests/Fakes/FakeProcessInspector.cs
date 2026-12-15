using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeProcessInspector : IProcessInspector
{
    public Dictionary<int, ProcessInfo> Processes { get; } = new();

    public ProcessInfo Get(int processId) =>
        Processes.TryGetValue(processId, out var info)
            ? info
            : new ProcessInfo(processId, "<unknown>", null, null, null, null, null, null, null, null, false, null, false, null, []);

    public IReadOnlyList<ProcessInfo> GetMany(IEnumerable<int> processIds) =>
        processIds.Distinct().Select(Get).ToList();

    public IReadOnlyList<ProcessInfo> GetFamily(ProcessInfo process) =>
        Processes.Values.Where(p => p.ParentProcessId == process.ProcessId || p.ProcessId == process.ParentProcessId).ToArray();

    public IReadOnlyList<ProcessInfo> GetDotnetProcesses() =>
        Processes.Values.Where(p => p.Name == "dotnet").ToArray();
}
