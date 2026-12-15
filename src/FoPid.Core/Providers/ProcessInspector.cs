using System.Diagnostics;
using System.Management;
using System.Text.RegularExpressions;
using FoPid.Core.Model;
using FoPid.Core.Native;
using FoPid.Core.Remediation;

namespace FoPid.Core.Providers;

public sealed class ProcessInspector : IProcessInspector
{
    internal const string ExitedName = "<exited>";

    private static readonly Regex SecretMaskPattern = new(
        @"(?i)\b(password|pwd|secret|token|apikey|api_key|accountkey|key)\s*=\s*([^;""\s]+)",
        RegexOptions.Compiled);

    private readonly IServiceInspector _serviceInspector;

    public ProcessInspector(IServiceInspector serviceInspector) =>
        _serviceInspector = serviceInspector;

    public ProcessInfo Get(int processId) =>
        GetMany(new[] { processId }).FirstOrDefault()
        ?? CreateMinimal(processId, ExitedName, exited: true);

    public IReadOnlyList<ProcessInfo> GetMany(IEnumerable<int> processIds)
    {
        var pidList = processIds.Distinct().ToList();
        if (pidList.Count == 0)
            return Array.Empty<ProcessInfo>();

        var where = string.Join(" OR ", pidList.Select(pid => $"ProcessId = {pid}"));
        return Inspect(pidList, QueryWmiBatch(where));
    }

    public IReadOnlyList<ProcessInfo> GetFamily(ProcessInfo process)
    {
        var where = $"ParentProcessId = {process.ProcessId}";
        if (process.ParentProcessId is > 0)
            where += $" OR ProcessId = {process.ParentProcessId}";
        var family = QueryWmiBatch(where, includeOwner: false);
        return Inspect(family.Keys.ToList(), family);
    }

    public IReadOnlyList<ProcessInfo> GetDotnetProcesses()
    {
        var hosts = QueryWmiBatch("Name = 'dotnet.exe'", includeOwner: false, bestEffort: false);
        return Inspect(hosts.Keys.ToList(), hosts);
    }

    private IReadOnlyList<ProcessInfo> Inspect(List<int> pidList, Dictionary<int, WmiProcessData> wmiData)
    {
        var servicesByPid = _serviceInspector
            .GetServicesForProcesses(pidList)
            .GroupBy(service => service.ProcessId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<ServiceInfo>)group.ToList());

        var results = new List<ProcessInfo>(pidList.Count);
        foreach (var pid in pidList)
        {
            results.Add(BuildProcessInfo(pid, wmiData, servicesByPid));
        }

        return results;
    }

    internal static string? MaskSecrets(string? commandLine) =>
        string.IsNullOrEmpty(commandLine)
            ? commandLine
            : SecretMaskPattern.Replace(commandLine, "$1=***");

    private static ProcessInfo BuildProcessInfo(
        int pid,
        IReadOnlyDictionary<int, WmiProcessData> wmiData,
        IReadOnlyDictionary<int, IReadOnlyList<ServiceInfo>> servicesByPid)
    {
        string name;
        DateTime? startTime = null;
        var hasMainWindow = false;
        string? mainWindowTitle = null;

        try
        {
            using var process = Process.GetProcessById(pid);
            name = process.ProcessName;
            try
            {
                startTime = process.StartTime;
            }
            catch
            {
                // Best-effort
            }

            try
            {
                hasMainWindow = process.MainWindowHandle != IntPtr.Zero;
                mainWindowTitle = process.MainWindowTitle;
            }
            catch
            {
                // Best-effort
            }
        }
        catch (ArgumentException)
        {
            return CreateMinimal(pid, ExitedName, exited: true);
        }
        catch
        {
            name = "<unknown>";
        }

        var executablePath = ProcessNative.TryGetProcessImagePath(pid);
        string? description = null;
        string? companyName = null;

        if (!string.IsNullOrEmpty(executablePath))
        {
            try
            {
                var versionInfo = FileVersionInfo.GetVersionInfo(executablePath);
                description = versionInfo.FileDescription;
                companyName = versionInfo.CompanyName;
            }
            catch
            {
                // Best-effort
            }
        }

        var isElevated = ProcessNative.TryGetIsElevated(pid);

        wmiData.TryGetValue(pid, out var wmi);
        var commandLine = MaskSecrets(wmi?.CommandLine);
        var parentProcessId = wmi?.ParentProcessId;
        var userName = wmi?.UserName;

        servicesByPid.TryGetValue(pid, out var services);
        services ??= Array.Empty<ServiceInfo>();

        var isProtected = ProtectedProcesses.IsHardBlocked(pid, name, out var protectionReason);

        return new ProcessInfo(
            pid,
            name,
            executablePath,
            commandLine,
            userName,
            startTime,
            isElevated,
            description,
            companyName,
            parentProcessId,
            hasMainWindow,
            mainWindowTitle,
            isProtected,
            isProtected ? protectionReason : null,
            services);
    }

    private static ProcessInfo CreateMinimal(int pid, string name, bool exited)
    {
        var isProtected = ProtectedProcesses.IsHardBlocked(pid, name, out var protectionReason);
        return new ProcessInfo(
            pid,
            name,
            ExecutablePath: null,
            CommandLine: null,
            UserName: null,
            StartTime: null,
            IsElevated: null,
            Description: null,
            CompanyName: null,
            ParentProcessId: null,
            HasMainWindow: false,
            MainWindowTitle: null,
            IsProtected: isProtected,
            ProtectionReason: isProtected ? protectionReason : null,
            Services: Array.Empty<ServiceInfo>());
    }

    private static Dictionary<int, WmiProcessData> QueryWmiBatch(string where, bool includeOwner = true, bool bestEffort = true)
    {
        var results = new Dictionary<int, WmiProcessData>();

        try
        {
            var query =
                $"SELECT ProcessId, CommandLine, ParentProcessId, ExecutablePath FROM Win32_Process WHERE {where}";

            using var searcher = new ManagementObjectSearcher(query);
            foreach (var obj in searcher.Get().OfType<ManagementObject>())
            {
                using (obj)
                {
                    var pid = Convert.ToInt32(obj["ProcessId"]);
                    var commandLine = obj["CommandLine"]?.ToString();
                    int? parentProcessId = obj["ParentProcessId"] is null
                        ? null
                        : Convert.ToInt32(obj["ParentProcessId"]);

                    string? userName = null;
                    if (!includeOwner)
                    {
                        results[pid] = new WmiProcessData(commandLine, parentProcessId, null);
                        continue;
                    }
                    try
                    {
                        var owner = obj.InvokeMethod("GetOwner", null);
                        if (owner is ManagementBaseObject ownerData)
                        {
                            var domain = ownerData["Domain"]?.ToString();
                            var user = ownerData["User"]?.ToString();
                            if (!string.IsNullOrEmpty(user))
                            {
                                userName = string.IsNullOrEmpty(domain) ? user : $"{domain}\\{user}";
                            }
                        }
                    }
                    catch
                    {
                        // Best-effort
                    }

                    results[pid] = new WmiProcessData(commandLine, parentProcessId, userName);
                }
            }
        }
        catch when (bestEffort)
        {
            // Best-effort — partial or empty results are acceptable
        }

        return results;
    }

    private sealed record WmiProcessData(string? CommandLine, int? ParentProcessId, string? UserName);
}
