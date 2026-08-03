using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public interface IServiceInspector
{
    IReadOnlyList<ServiceInfo> GetServicesForProcess(int processId);
    IReadOnlyList<ServiceInfo> GetServicesForProcesses(IEnumerable<int> processIds);
}
