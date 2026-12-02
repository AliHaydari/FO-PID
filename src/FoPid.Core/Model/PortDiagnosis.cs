namespace FoPid.Core.Model;

public sealed record PortDiagnosis(
    int Port,
    PortProtocol Protocol,
    PortVerdict Verdict,
    DateTimeOffset CheckedAt,
    TimeSpan Duration,
    bool WasElevated,
    IReadOnlyList<BindProbeResult> Probes,
    IReadOnlyList<SocketOwner> SocketOwners,
    IReadOnlyList<ProcessInfo> Processes,
    IReadOnlyList<HttpSysRegistration> HttpSysRegistrations,
    IReadOnlyList<ExcludedPortRange> MatchingExclusions,
    IReadOnlyList<UrlAclEntry> MatchingUrlAcls,
    IReadOnlyList<PortProxyEntry> MatchingPortProxies,
    bool IsInRegistryReservedPorts,
    DynamicPortRange? TcpDynamicRangeV4,
    bool IsInsideDynamicRange,
    IReadOnlyList<RemediationOption> Remediations,
    IReadOnlyList<SystemHealthWarning> Warnings,
    IReadOnlyList<string> CollectionErrors)   // non-fatal provider failures, shown in a footer
{
    public FirewallInfo? Firewall { get; init; }
    public IReadOnlyList<OwnerHint> OwnerHints { get; init; } = [];
}
