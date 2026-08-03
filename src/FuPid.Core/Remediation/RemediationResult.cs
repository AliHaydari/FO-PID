using FuPid.Core.Model;

namespace FuPid.Core.Remediation;

public sealed record RemediationResult(
    bool Succeeded,
    string Message,
    bool RequiresReDiagnosis = true,
    RemediationOption? SuggestedFollowUp = null);
