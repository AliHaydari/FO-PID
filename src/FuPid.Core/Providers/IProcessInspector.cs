using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public interface IProcessInspector
{
    ProcessInfo Get(int processId);
    IReadOnlyList<ProcessInfo> GetMany(IEnumerable<int> processIds);
}
