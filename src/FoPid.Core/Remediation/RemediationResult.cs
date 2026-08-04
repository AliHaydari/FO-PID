using FoPid.Core.Model;

namespace FoPid.Core.Remediation;

public sealed record RemediationResult(
    bool Succeeded,
    string Message,
    bool RequiresReDiagnosis = true,
    RemediationOption? SuggestedFollowUp = null);
