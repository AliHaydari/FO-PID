using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface IProcessInspector
{
    ProcessInfo Get(int processId);
    IReadOnlyList<ProcessInfo> GetMany(IEnumerable<int> processIds);
    IReadOnlyList<ProcessInfo> GetFamily(ProcessInfo process);
    IReadOnlyList<ProcessInfo> GetDotnetProcesses();
}
