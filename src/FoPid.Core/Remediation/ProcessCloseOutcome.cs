namespace FoPid.Core.Remediation;

public enum ProcessCloseOutcome
{
    Exited,
    CloseRequested,
    EndRequested,
    NoWindow,
    TargetChanged,
    Blocked,
    AccessDenied,
    Failed,
}
