namespace FuPid.Core.Model;

public sealed record ProcessInfo(
    int ProcessId,
    string Name,                  // never null; "<unknown>" / "<exited>" when unresolvable
    string? ExecutablePath,
    string? CommandLine,          // already secret-masked, see §13
    string? UserName,             // "DOMAIN\user"
    DateTime? StartTime,
    bool? IsElevated,             // null == could not determine
    string? Description,          // FileVersionInfo.FileDescription
    string? CompanyName,
    int? ParentProcessId,
    bool HasMainWindow,
    string? MainWindowTitle,
    bool IsProtected,
    string? ProtectionReason,
    IReadOnlyList<ServiceInfo> Services);
