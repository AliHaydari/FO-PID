namespace FuPid.Core.Model;

public sealed record ServiceInfo(
    string ServiceName, string DisplayName, string Status,
    int ProcessId, bool CanStop, string? StartMode);
