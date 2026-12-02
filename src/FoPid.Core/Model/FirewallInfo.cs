namespace FoPid.Core.Model;

public enum FirewallStatus { Unknown, Allowed, Blocked, NoRuleDefaultBlock, FirewallOff }

public sealed record FirewallRuleInfo(
    string Name,
    bool Allow,
    string Profiles,
    string? ProgramPath,
    bool MatchesAnyPort);

public sealed record FirewallInfo(
    FirewallStatus Status,
    string ActiveProfiles,
    bool? DefaultInboundBlock,
    IReadOnlyList<FirewallRuleInfo> Rules,
    string? Error);
