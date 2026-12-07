using FoPid.Core.Model;

namespace FoPid.Core.Remediation;

public interface IRemediationExecutor
{
    ProcessCloseOutcome CloseProcess(ProcessInfo target, bool force);

    Task<RemediationResult> ExecuteAsync(
        RemediationOption option,
        PortDiagnosis diagnosis,
        CancellationToken ct);
}
