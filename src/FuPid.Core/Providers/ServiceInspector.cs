using System.Management;
using System.ServiceProcess;
using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public sealed class ServiceInspector : IServiceInspector
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(5);
    private readonly object _lock = new();
    private IReadOnlyList<ServiceInfo>? _cache;
    private DateTime _cacheExpiryUtc;

    public IReadOnlyList<ServiceInfo> GetServicesForProcess(int processId) =>
        GetServicesForProcesses(new[] { processId });

    public IReadOnlyList<ServiceInfo> GetServicesForProcesses(IEnumerable<int> processIds)
    {
        var pidSet = processIds.ToHashSet();
        if (pidSet.Count == 0)
            return Array.Empty<ServiceInfo>();

        return GetAllServices()
            .Where(service => pidSet.Contains(service.ProcessId))
            .ToList();
    }

    private IReadOnlyList<ServiceInfo> GetAllServices()
    {
        lock (_lock)
        {
            if (_cache is not null && DateTime.UtcNow < _cacheExpiryUtc)
                return _cache;

            _cache = QueryServices();
            _cacheExpiryUtc = DateTime.UtcNow.Add(CacheDuration);
            return _cache;
        }
    }

    private static List<ServiceInfo> QueryServices()
    {
        var results = new List<ServiceInfo>();

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, DisplayName, State, ProcessId, StartMode FROM Win32_Service WHERE ProcessId <> 0");

            foreach (var obj in searcher.Get().OfType<ManagementObject>())
            {
                using (obj)
                {
                    var name = obj["Name"]?.ToString();
                    if (string.IsNullOrEmpty(name))
                        continue;

                    var displayName = obj["DisplayName"]?.ToString() ?? name;
                    var status = obj["State"]?.ToString() ?? "Unknown";
                    var processId = Convert.ToInt32(obj["ProcessId"]);
                    var startMode = obj["StartMode"]?.ToString();

                    var canStop = false;
                    try
                    {
                        using var controller = new ServiceController(name);
                        canStop = controller.CanStop;
                    }
                    catch
                    {
                        // Best-effort per §7.4
                    }

                    results.Add(new ServiceInfo(name, displayName, status, processId, canStop, startMode));
                }
            }
        }
        catch
        {
            // Best-effort — return whatever was collected
        }

        return results;
    }
}
