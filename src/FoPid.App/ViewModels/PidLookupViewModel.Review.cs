using System.Text.RegularExpressions;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Remediation;

namespace FoPid.App.ViewModels;

public sealed partial class PidLookupViewModel
{
    private ProcessLink[] ReviewHosts(ProcessLookupResult[] hosts, DateTime now)
    {
        var entries = hosts.Select(host =>
        {
            var label = ProcessLabel.From(host.Process);
            return new
            {
                Host = host,
                Label = label,
                Target = ReviewTarget(host.Process, label),
                Listening = host.Sockets.Any(s => PortDiagnosticEngine.IsListener(s, s.Protocol))
            };
        });

        // A launcher and its own child can both name the project, particularly with dotnet watch.
        var groups = entries.GroupBy(e =>
        {
            var parent = e.Host.Parent?.Process;
            if (e.Target is null || (parent is not null &&
                string.Equals(ReviewTarget(parent, ProcessLabel.From(parent)), e.Target, StringComparison.OrdinalIgnoreCase)))
                return $"pid:{e.Host.Process.ProcessId}";
            return $"target:{e.Target}";
        }, StringComparer.OrdinalIgnoreCase);

        var rows = new List<ProcessLink>(hosts.Length);
        foreach (var group in groups.OrderByDescending(g => g.Any(e => e.Listening))
                     .ThenByDescending(g => g.Count() > 1)
                     .ThenByDescending(g => g.Max(e => e.Host.Process.StartTime)))
        {
            var newest = group.Max(e => e.Host.Process.StartTime);
            foreach (var entry in group.OrderByDescending(e => e.Host.Process.StartTime))
            {
                var host = entry.Host;
                var process = host.Process;
                var parent = host.Parent?.Process;
                var runtime = process.StartTime is { } start && start <= now ? now - start : (TimeSpan?)null;
                var link = Link(host, label: entry.Label);
                rows.Add(link with
                {
                    Target = link.Target ?? (entry.Label.Target is null ? entry.Target : null),
                    InstanceCount = group.Count(),
                    IsOlder = process.StartTime < newest,
                    IsRelativeMatch = group.Count() > 1 && !Path.IsPathFullyQualified(entry.Target!),
                    PossibleLeftover = entry.Target is not null && host.ParentExited && runtime.HasValue,
                    ParentPid = process.ParentProcessId is > 0 && process.ParentProcessId != process.ProcessId
                        ? process.ParentProcessId : null,
                    ParentTitle = parent is null ? null : ProcessLabel.From(parent).Heading(parent.ProcessId),
                    ParentExited = host.ParentExited,
                    Uptime = runtime is { } t ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}" : null
                });
            }
        }
        return rows.ToArray();
    }

    private static string? ReviewTarget(ProcessInfo process, ProcessLabel label)
    {
        if (process.IsProtected || process.Services.Count > 0 || ProtectedProcesses.IsWarned(process.Name)
            || process.Name.StartsWith('<') || label.Verb is not (null or "run" or "watch"))
            return null;

        var host = process.Name.ToLowerInvariant();
        if (host.EndsWith(".exe", StringComparison.Ordinal))
            host = host[..^4];
        var path = host switch
        {
            "dotnet" or "node" => label.Target,
            _ when Regex.IsMatch(host, @"^py(?:thon)?w?(?:[0-9]+(?:\.[0-9]+)?)?$") =>
                ProcessLabel.PythonScript(process.CommandLine),
            _ => process.ExecutablePath
        };
        if (string.IsNullOrWhiteSpace(path))
            return null;
        path = path.Replace('/', '\\');
        if (host == "dotnet" && (path.Contains(@"\dotnet\sdk\", StringComparison.OrdinalIgnoreCase)
            || Path.GetFileName(path).ToLowerInvariant() is "msbuild.dll" or "vbcscompiler.dll" or "testhost.dll" or "vstest.console.dll"))
            return null;

        // Resolving a relative target against FO-PID's own working directory would invent a project path.
        if (!Path.IsPathFullyQualified(path))
            return path.StartsWith(@".\", StringComparison.Ordinal) ? path[2..] : path;
        try { return Path.GetFullPath(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }
}
