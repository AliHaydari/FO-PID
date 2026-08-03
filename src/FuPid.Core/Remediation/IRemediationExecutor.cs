using FuPid.Core.Model;

namespace FuPid.Core.Remediation;

public interface IRemediationExecutor
{
    Task<RemediationResult> ExecuteAsync(
        RemediationOption option,
        PortDiagnosis diagnosis,
        CancellationToken ct);
}
