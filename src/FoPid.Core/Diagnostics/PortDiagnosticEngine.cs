using System.Diagnostics;
using System.Net;
using FoPid.Core.Model;
using FoPid.Core.Parsing;
using FoPid.Core.Platform;
using FoPid.Core.Providers;

namespace FoPid.Core.Diagnostics;

public sealed class PortDiagnosticEngine : IPortDiagnosticEngine
{
    private static readonly TimeSpan TotalBudget = TimeSpan.FromSeconds(10);
    private const string ElevationNote =
        "A socket holds this port but its owner is not visible — try running elevated";

    private readonly ISocketProbe _probe;
    private readonly ISocketTableProvider _socketTable;
    private readonly IExcludedPortRangeProvider _exclusions;
    private readonly IDynamicPortRangeProvider _dynamicRanges;
    private readonly IReservedPortsProvider _reservedPorts;
    private readonly IHttpSysInspector _httpSys;
    private readonly IUrlAclProvider _urlAcls;
    private readonly IPortProxyProvider _portProxies;
    private readonly IProcessInspector _processInspector;
    private readonly IFirewallInspector _firewall;
    private readonly IContainerOwnerResolver _owners;
    private readonly IElevationContext _elevation;
    private readonly RemediationPlanner _planner;
    private readonly SystemHealthChecker _healthChecker;

    public PortDiagnosticEngine(
        ISocketProbe probe,
        ISocketTableProvider socketTable,
        IExcludedPortRangeProvider exclusions,
        IDynamicPortRangeProvider dynamicRanges,
        IReservedPortsProvider reservedPorts,
        IHttpSysInspector httpSys,
        IUrlAclProvider urlAcls,
        IPortProxyProvider portProxies,
        IProcessInspector processInspector,
        IFirewallInspector firewall,
        IContainerOwnerResolver owners,
        IElevationContext elevation,
        RemediationPlanner planner,
        SystemHealthChecker healthChecker)
    {
        _probe = probe;
        _socketTable = socketTable;
        _exclusions = exclusions;
        _dynamicRanges = dynamicRanges;
        _reservedPorts = reservedPorts;
        _httpSys = httpSys;
        _urlAcls = urlAcls;
        _portProxies = portProxies;
        _processInspector = processInspector;
        _firewall = firewall;
        _owners = owners;
        _elevation = elevation;
        _planner = planner;
        _healthChecker = healthChecker;
    }

    public async Task<PortDiagnosis> DiagnoseAsync(int port, PortProtocol protocol, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var errors = new List<string>();

        using var budgetCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budgetCts.CancelAfter(TotalBudget);
        var budgetCt = budgetCts.Token;

        var probesTask = SafeCollectAsync(
            "Bind probe", () => Task.FromResult(_probe.ProbeAll(port, protocol)),
            Array.Empty<BindProbeResult>(), errors, ct);
        var socketsTask = SafeCollectAsync(
            "Socket table", () => Task.FromResult(_socketTable.GetAll()),
            Array.Empty<SocketOwner>(), errors, ct);
        var exclusionsTask = SafeCollectAsync(
            "Excluded port ranges", () => _exclusions.GetAllAsync(budgetCt),
            Array.Empty<ExcludedPortRange>(), errors, ct);
        var dynamicTask = SafeCollectAsync(
            "Dynamic port ranges", () => _dynamicRanges.GetAllAsync(budgetCt),
            Array.Empty<DynamicPortRange>(), errors, ct);
        var reservedTask = SafeCollectAsync(
            "Reserved ports", () => Task.FromResult(_reservedPorts.GetReservedRanges()),
            Array.Empty<(int, int)>(), errors, ct);
        var httpSysTask = SafeCollectAsync(
            "HTTP.SYS servicestate", () => _httpSys.GetRegistrationsAsync(budgetCt),
            Array.Empty<HttpSysRegistration>(), errors, ct);
        var urlAclTask = SafeCollectAsync(
            "URL ACL", () => _urlAcls.GetAllAsync(budgetCt),
            Array.Empty<UrlAclEntry>(), errors, ct);
        var portProxyTask = SafeCollectAsync(
            "Port proxy", () => _portProxies.GetAllAsync(budgetCt),
            Array.Empty<PortProxyEntry>(), errors, ct);

        await Task.WhenAll(
            probesTask, socketsTask, exclusionsTask, dynamicTask,
            reservedTask, httpSysTask, urlAclTask, portProxyTask);

        var probes = probesTask.Result;
        var allSockets = socketsTask.Result;
        var allExclusions = exclusionsTask.Result;
        var dynamicRangeList = dynamicTask.Result;
        var reservedRanges = reservedTask.Result;
        var httpRegistrations = httpSysTask.Result;
        var allUrlAcls = urlAclTask.Result;
        var allPortProxies = portProxyTask.Result;

        var portSockets = FilterSockets(allSockets, port, protocol);
        var matchingExclusions = allExclusions.Where(e => e.Protocol == protocol && e.Contains(port)).ToList();
        var matchingPortProxies = allPortProxies.Where(p => protocol == PortProtocol.Tcp && p.ListenPort == port).ToList();
        var matchingUrlAcls = allUrlAcls.Where(u => protocol == PortProtocol.Tcp && u.Port == port).ToList();
        var isInRegistryReserved = reservedRanges.Any(r => port >= r.Start && port <= r.End);

        var tcpDynamicV4 = dynamicRangeList.FirstOrDefault(r =>
            r.Protocol == PortProtocol.Tcp && !r.IsIPv6);
        var isInsideDynamic = protocol == PortProtocol.Tcp && tcpDynamicV4?.Contains(port) == true;

        var (verdict, verdictErrors, portWarnings) = DetermineVerdict(
            port, protocol, probes, portSockets, httpRegistrations,
            matchingExclusions, matchingPortProxies, isInRegistryReserved);

        foreach (var note in verdictErrors)
            errors.Add(note);

        var pids = portSockets.Where(s => !s.IsTimeWait()).Select(s => s.ProcessId).Distinct().ToList();
        if (verdict == PortVerdict.OccupiedByHttpSys)
        {
            foreach (var reg in httpRegistrations.Where(r => HttpSysCoversPort(r, port)))
                if (!pids.Contains(reg.ProcessId))
                    pids.Add(reg.ProcessId);
        }

        var processes = pids.Count > 0
            ? _processInspector.GetMany(pids)
            : [];

        var ownerPaths = processes.Select(p => p.ExecutablePath).OfType<string>().ToList();
        var firewall = await SafeCollectAsync(
            "Firewall", async () => (FirewallInfo?)await _firewall.InspectAsync(port, protocol, budgetCt, ownerPaths),
            (FirewallInfo?)null, errors, ct);
        if (firewall?.Error is { } fwError)
            errors.Add($"Firewall: {fwError}");

        var diagnosisWarnings = new List<SystemHealthWarning>(portWarnings);
        var loopbackOnly = verdict == PortVerdict.OccupiedByProcess && IsLoopbackOnly(portSockets, protocol);
        if (loopbackOnly)
            diagnosisWarnings.Add(new SystemHealthWarning(
                "LOOPBACK_ONLY",
                "Warning.LoopbackOnly.Title",
                "Warning.LoopbackOnly.Detail",
                port.ToString(),
                null));
        else if (verdict is PortVerdict.OccupiedByProcess or PortVerdict.Free
            && firewall?.Status is FirewallStatus.Blocked or FirewallStatus.NoRuleDefaultBlock)
            diagnosisWarnings.Add(new SystemHealthWarning(
                "FIREWALL_INBOUND_BLOCKED",
                "Warning.FirewallInboundBlocked.Title",
                "Warning.FirewallInboundBlocked.Detail",
                port.ToString(),
                null));

        IReadOnlyList<OwnerHint> ownerHints = [];
        if (verdict == PortVerdict.OccupiedByProcess)
            ownerHints = await SafeCollectAsync(
                "Owner attribution",
                () => _owners.ResolveAsync(port, protocol, processes.Select(p => p.Name).ToList(), budgetCt),
                ownerHints, errors, ct);
        var matchingHttp = httpRegistrations.Where(r => HttpSysCoversPort(r, port)).ToList();
        if (verdict == PortVerdict.OccupiedByHttpSys)
            ownerHints = [.. ownerHints, .. matchingHttp
                .Where(r => r.RequestQueueName is not null)
                .GroupBy(r => r.RequestQueueName!)
                .Select(g => new OwnerHint(OwnerKind.Iis, g.Key,
                    string.Join(", ", g.SelectMany(r => r.RegisteredUrls)
                        .Where(u => u.Contains($":{port}/", StringComparison.Ordinal))
                        .Distinct(StringComparer.OrdinalIgnoreCase))))];

        var remediations = _planner.Plan(new PortDiagnosis(
            port, protocol, verdict, DateTimeOffset.UtcNow, sw.Elapsed,
            _elevation.IsElevated, probes, portSockets, processes,
            matchingHttp, matchingExclusions, matchingUrlAcls, matchingPortProxies,
            isInRegistryReserved, tcpDynamicV4, isInsideDynamic,
            [], diagnosisWarnings, errors)
        {
            Firewall = firewall
        });

        if (verdict == PortVerdict.OccupiedByProcess && errors.Any(e => e.Contains(ElevationNote)))
            remediations = [RemediationPlanner.CreateRelaunchElevated(), .. remediations];

        var interim = new PortDiagnosis(
            port, protocol, verdict, DateTimeOffset.UtcNow, sw.Elapsed,
            _elevation.IsElevated, probes, portSockets, processes,
            matchingHttp, matchingExclusions, matchingUrlAcls, matchingPortProxies,
            isInRegistryReserved, tcpDynamicV4, isInsideDynamic,
            remediations, diagnosisWarnings, errors)
        {
            Firewall = firewall,
            OwnerHints = ownerHints
        };

        foreach (var w in _healthChecker.Check(interim, allExclusions, dynamicRangeList, _elevation.IsElevated))
            if (!diagnosisWarnings.Any(d => d.Id == w.Id))
                diagnosisWarnings.Add(w);

        sw.Stop();

        return interim with
        {
            Duration = sw.Elapsed,
            Warnings = diagnosisWarnings
        };
    }

    private static (PortVerdict Verdict, List<string> Errors, List<SystemHealthWarning> Warnings) DetermineVerdict(
        int port,
        PortProtocol protocol,
        IReadOnlyList<BindProbeResult> probes,
        IReadOnlyList<SocketOwner> portSockets,
        IReadOnlyList<HttpSysRegistration> httpRegistrations,
        IReadOnlyList<ExcludedPortRange> matchingExclusions,
        IReadOnlyList<PortProxyEntry> matchingPortProxies,
        bool isInRegistryReserved)
    {
        var errors = new List<string>();
        var warnings = new List<SystemHealthWarning>();

        if (portSockets.Any(s => s.ProcessId == 4) && HttpSysCoversPort(httpRegistrations, port))
            return (PortVerdict.OccupiedByHttpSys, errors, warnings);

        if (HasListenOrUdp(portSockets, protocol))
            return (PortVerdict.OccupiedByProcess, errors, warnings);

        if (matchingPortProxies.Count > 0)
            return (PortVerdict.OccupiedByPortProxy, errors, warnings);

        var hasAccessDenied = probes.Any(p => p.NativeErrorCode == 10013);
        if (hasAccessDenied && matchingExclusions.Count > 0)
            return (PortVerdict.BlockedByExclusion, errors, warnings);

        if (hasAccessDenied && isInRegistryReserved)
            return (PortVerdict.BlockedByReservation, errors, warnings);

        if (hasAccessDenied)
            return (PortVerdict.BlockedPrivileged, errors, warnings);

        var hasAddrInUse = probes.Any(p => p.NativeErrorCode == 10048);
        var noActiveSockets = portSockets.All(s => s.IsTimeWait());
        if (hasAddrInUse && noActiveSockets)
        {
            errors.Add(ElevationNote);
            return (PortVerdict.OccupiedByProcess, errors, warnings);
        }

        if (noActiveSockets && probes.Count > 0 && probes.All(p => p.Succeeded))
        {
            if (portSockets.Count == 0)
                return (PortVerdict.Free, errors, warnings);

            warnings.Add(new SystemHealthWarning(
                "PORT_IN_TIME_WAIT",
                "Warning.PortInTimeWait.Title",
                "Warning.PortInTimeWait.Detail",
                port.ToString(),
                null));
            return (PortVerdict.Free, errors, warnings);
        }

        return (PortVerdict.Indeterminate, errors, warnings);
    }

    private static async Task<T> SafeCollectAsync<T>(
        string sourceName,
        Func<Task<T>> action,
        T emptyOnError,
        List<string> errors,
        CancellationToken userCt)
    {
        try
        {
            return await action();
        }
        catch (OperationCanceledException) when (userCt.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            errors.Add($"{sourceName}: collection timed out.");
            return emptyOnError;
        }
        catch (Exception ex)
        {
            errors.Add($"{sourceName}: {ex.Message}");
            return emptyOnError;
        }
    }

    private static IReadOnlyList<SocketOwner> FilterSockets(
        IReadOnlyList<SocketOwner> all, int port, PortProtocol protocol) =>
        all.Where(s => s.LocalPort == port && s.Protocol == protocol).ToList();

    /// <summary>The listener rule: any UDP row, or a TCP row in the Listen state.</summary>
    public static bool IsListener(SocketOwner row, PortProtocol protocol) =>
        protocol == PortProtocol.Udp || row.State == TcpConnState.Listen;

    public static int[] GetOwnerPids(PortDiagnosis diagnosis)
    {
        IEnumerable<int> ids = diagnosis.Verdict switch
        {
            PortVerdict.OccupiedByHttpSys => diagnosis.HttpSysRegistrations.Select(r => r.ProcessId),
            PortVerdict.OccupiedByProcess when diagnosis.SocketOwners.Count == 0 =>
                diagnosis.Processes.Select(p => p.ProcessId),
            PortVerdict.OccupiedByProcess => diagnosis.SocketOwners
                .Where(s => s.LocalPort == diagnosis.Port && s.Protocol == diagnosis.Protocol && IsListener(s, diagnosis.Protocol))
                .Select(s => s.ProcessId),
            _ => []
        };
        return ids.Where(pid => pid > 0).Distinct().Order().ToArray();
    }

    private static bool HasListenOrUdp(IReadOnlyList<SocketOwner> rows, PortProtocol protocol) =>
        rows.Any(r => IsListener(r, protocol));

    /// <summary>True when the port has listeners and every one of them is bound to a loopback address.</summary>
    public static bool IsLoopbackOnly(IReadOnlyList<SocketOwner> rows, PortProtocol protocol)
    {
        var listeners = rows.Where(r => IsListener(r, protocol)).ToList();
        return listeners.Count > 0
            && listeners.All(IsLoopbackBound);
    }

    public static bool IsLoopbackBound(SocketOwner row) =>
        IPAddress.TryParse(row.LocalAddress, out var ip) && IPAddress.IsLoopback(ip);

    private static bool HttpSysCoversPort(IReadOnlyList<HttpSysRegistration> registrations, int port)
    {
        foreach (var reg in registrations)
            foreach (var url in reg.RegisteredUrls)
                if (UrlPortExtractor.Extract(url) == port)
                    return true;

        return false;
    }

    internal static bool HttpSysCoversPort(HttpSysRegistration registration, int port) =>
        registration.RegisteredUrls.Any(url => UrlPortExtractor.Extract(url) == port);
}
