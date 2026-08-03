namespace FuPid.Core.Remediation;

public static class ProtectedProcesses
{
    // Hard block — the kill is refused outright
    private static readonly HashSet<int> BlockedPids = new() { 0, 4 };
    private static readonly HashSet<string> BlockedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "system", "idle", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso",
        "memory compression", "registry", "secure system", "fontdrvhost", "dwm"
    };

    // Soft warn — allowed, but the confirmation dialog shows an extra red warning
    private static readonly HashSet<string> WarnNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "svchost", "explorer", "sihost", "taskhostw", "runtimebroker", "ctfmon",
        "msmpeng", "searchindexer", "wudfhost", "spoolsv"
    };

    public static bool IsHardBlocked(int pid, string? name, out string reason)
    {
        if (BlockedPids.Contains(pid))
        {
            reason = $"PID {pid} is a protected system process and cannot be terminated.";
            return true;
        }

        if (!string.IsNullOrEmpty(name) && BlockedNames.Contains(name))
        {
            reason = $"Process '{name}' is a protected system process and cannot be terminated.";
            return true;
        }

        reason = string.Empty;
        return false;
    }

    public static bool IsWarned(string? name) =>
        !string.IsNullOrEmpty(name) && WarnNames.Contains(name);
}
