using System.Collections;
using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public sealed class FirewallInspector : IFirewallInspector
{
    private const int DirectionIn = 1;
    private const int ActionAllow = 1;
    private const int ProfileDomain = 1, ProfilePrivate = 2, ProfilePublic = 4;

    public Task<FirewallInfo> InspectAsync(
        int port, PortProtocol protocol, CancellationToken ct, IReadOnlyCollection<string>? ownerPaths = null) =>
        Task.Run(() => Inspect(port, protocol, ownerPaths ?? []), ct);

    internal sealed record RawRule(
        string Name, bool Allow, string Profiles, string? ProgramPath, string? LocalPorts, string? Grouping);

    private static FirewallInfo Inspect(int port, PortProtocol protocol, IReadOnlyCollection<string> ownerPaths)
    {
        try
        {
            var type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2")
                ?? throw new InvalidOperationException("Windows Firewall COM API not available");
            dynamic policy = Activator.CreateInstance(type)!;

            int current = policy.CurrentProfileTypes;
            var active = new[] { ProfileDomain, ProfilePrivate, ProfilePublic }.Where(p => (current & p) != 0).ToList();
            var enabled = active.Where(p => (bool)policy.FirewallEnabled[p]).ToList();
            var names = string.Join(", ", active.Select(ProfileName));
            if (enabled.Count == 0)
                return new FirewallInfo(FirewallStatus.FirewallOff, names, null, [], null);

            var defaultBlock = enabled.Any(p => (int)policy.DefaultInboundAction[p] != ActionAllow);
            var proto = protocol == PortProtocol.Tcp ? 6 : 17;
            var activeMask = enabled.Aggregate(0, (a, p) => a | p);
            var raw = new List<RawRule>();

            foreach (dynamic rule in (IEnumerable)policy.Rules)
            {
                if (!(bool)rule.Enabled || (int)rule.Direction != DirectionIn) continue;
                int ruleProto = rule.Protocol;
                int profiles = rule.Profiles;
                if ((profiles & activeMask) == 0 || (ruleProto != 256 && ruleProto != proto)) continue;
                string? program = rule.ApplicationName;
                string? grouping = rule.Grouping;
                raw.Add(new RawRule(
                    (string)rule.Name, (int)rule.Action == ActionAllow,
                    string.Join(", ", new[] { ProfileDomain, ProfilePrivate, ProfilePublic }
                        .Where(p => (profiles & p) != 0).Select(ProfileName)),
                    string.IsNullOrEmpty(program) ? null : program,
                    (string?)rule.LocalPorts, grouping));
            }

            var rules = SelectRelevant(raw, port, ownerPaths);

            return new FirewallInfo(Summarize(false, defaultBlock, rules), names, defaultBlock, rules, null);
        }
        catch (Exception ex)
        {
            return new FirewallInfo(FirewallStatus.Unknown, "", null, [], ex.Message);
        }
    }

    private static string ProfileName(int p) => p switch
    {
        ProfileDomain => "Domain",
        ProfilePrivate => "Private",
        _ => "Public"
    };

    public enum PortMatch { None, Port, Any }

    // Keywords ("RPC", "IPHTTPSIn", ...) are ignored; an empty/null spec means any port.
    internal static PortMatch MatchLocalPorts(string? spec, int port)
    {
        if (string.IsNullOrWhiteSpace(spec) || spec.Trim() == "*")
            return PortMatch.Any;

        foreach (var part in spec.Split(','))
        {
            var t = part.Trim();
            var dash = t.IndexOf('-');
            if (dash > 0)
            {
                if (int.TryParse(t[..dash], out var lo) && int.TryParse(t[(dash + 1)..], out var hi)
                    && port >= lo && port <= hi)
                    return PortMatch.Port;
            }
            else if (int.TryParse(t, out var single) && single == port)
                return PortMatch.Port;
        }

        return PortMatch.None;
    }

    // Relevant = explicit local-port match, or an any-port rule scoped to a program that owns the port.
    internal static IReadOnlyList<FirewallRuleInfo> SelectRelevant(
        IEnumerable<RawRule> rules, int port, IReadOnlyCollection<string> ownerPaths)
    {
        var owners = ownerPaths.Select(NormalizePath).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new List<FirewallRuleInfo>();
        foreach (var r in rules)
        {
            var match = MatchLocalPorts(r.LocalPorts, port);
            if (match == PortMatch.None) continue;
            var isAny = match == PortMatch.Any;
            if (isAny && (NormalizePath(r.ProgramPath) is not { } prog || !owners.Contains(prog))) continue;
            result.Add(new FirewallRuleInfo(DisplayName(r), r.Allow, r.Profiles, r.ProgramPath, isAny));
        }
        return result;
    }

    private static string? NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try { return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim())); }
        catch (ArgumentException) { return null; }
    }

    internal static string DisplayName(RawRule r)
    {
        if (!r.Name.StartsWith('@')) return r.Name;
        if (!string.IsNullOrWhiteSpace(r.Grouping) && !r.Grouping.StartsWith('@')) return r.Grouping;
        var file = string.IsNullOrWhiteSpace(r.ProgramPath) ? null : Path.GetFileName(r.ProgramPath);
        return string.IsNullOrEmpty(file) ? "(unnamed rule)" : file;
    }

    internal static FirewallStatus Summarize(bool firewallOff, bool defaultBlock, IReadOnlyList<FirewallRuleInfo> rules)
    {
        if (firewallOff) return FirewallStatus.FirewallOff;
        if (rules.Any(r => !r.Allow)) return FirewallStatus.Blocked;
        if (rules.Count > 0) return FirewallStatus.Allowed;
        return defaultBlock ? FirewallStatus.NoRuleDefaultBlock : FirewallStatus.Allowed;
    }
}
