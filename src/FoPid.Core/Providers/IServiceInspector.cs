using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface IServiceInspector
{
    IReadOnlyList<ServiceInfo> GetServicesForProcess(int processId);
    IReadOnlyList<ServiceInfo> GetServicesForProcesses(IEnumerable<int> processIds);
}
