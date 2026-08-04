using FoPid.Core.Model;

namespace FoPid.Core.Remediation;

public interface IRemediationExecutor
{
    Task<RemediationResult> ExecuteAsync(
        RemediationOption option,
        PortDiagnosis diagnosis,
        CancellationToken ct);
}
