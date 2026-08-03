using FuPid.Core.Model;
using FuPid.Core.Providers;

namespace FuPid.Core.Tests.Fakes;

public sealed class FakeProcessInspector : IProcessInspector
{
    public Dictionary<int, ProcessInfo> Processes { get; } = new();

    public ProcessInfo Get(int processId) =>
        Processes.TryGetValue(processId, out var info)
            ? info
            : new ProcessInfo(processId, "<unknown>", null, null, null, null, null, null, null, null, false, null, false, null, []);

    public IReadOnlyList<ProcessInfo> GetMany(IEnumerable<int> processIds) =>
        processIds.Distinct().Select(Get).ToList();
}
