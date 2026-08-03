using FuPid.Core.Model;

namespace FuPid.Core.Diagnostics;

public sealed class SystemHealthChecker
{
    public IReadOnlyList<SystemHealthWarning> Check(
        PortDiagnosis? diagnosis,
        IReadOnlyList<ExcludedPortRange> allExclusions,
        IReadOnlyList<DynamicPortRange> dynamicRanges,
        bool isElevated)
    {
        var warnings = new List<SystemHealthWarning>();

        foreach (var range in dynamicRanges.Where(r => r.Protocol == PortProtocol.Tcp))
        {
            if (!range.IsWindowsDefault && range.StartPort < 10000)
            {
                warnings.Add(new SystemHealthWarning(
                    "TCP_DYNAMIC_RANGE_ABNORMAL",
                    "Warning.TcpDynamicRangeAbnormal.Title",
                    "Warning.TcpDynamicRangeAbnormal.Detail",
                    $"{range.StartPort}/{range.NumberOfPorts}",
                    RemediationPlanner.CreateFixDynamicPortRange()));
                break;
            }
        }

        var hyperVCount = allExclusions.Count(e =>
            e.Protocol == PortProtocol.Tcp && !e.IsAdministered);
        if (hyperVCount > 8)
        {
            warnings.Add(new SystemHealthWarning(
                "MANY_HYPERV_EXCLUSIONS",
                "Warning.ManyHypervExclusions.Title",
                "Warning.ManyHypervExclusions.Detail",
                hyperVCount.ToString(),
                new RemediationOption(
                    "RESTART_WINNAT",
                    "Remediation.RestartWinnat.Title",
                    "Remediation.RestartWinnat.Description",
                    null,
                    RequiresElevation: true,
                    RequiresReboot: false,
                    Risk: RemediationRisk.Medium,
                    "Remediation.RestartWinnat.Confirm",
                    ["net stop winnat", "net start winnat"])));
        }

        if (diagnosis is not null
            && diagnosis.Protocol == PortProtocol.Tcp
            && diagnosis.IsInsideDynamicRange)
        {
            warnings.Add(new SystemHealthWarning(
                "PORT_INSIDE_DYNAMIC_RANGE",
                "Warning.PortInsideDynamicRange.Title",
                "Warning.PortInsideDynamicRange.Detail",
                diagnosis.Port.ToString(),
                new RemediationOption(
                    "RESERVE_PORT_PERSISTENT",
                    "Remediation.ReservePortPersistent.Title",
                    "Remediation.ReservePortPersistent.Description",
                    $"port {diagnosis.Port}",
                    RequiresElevation: true,
                    RequiresReboot: false,
                    Risk: RemediationRisk.Medium,
                    "Remediation.ReservePortPersistent.Confirm",
                    [
                        "net stop winnat",
                        $"netsh int ipv4 add excludedportrange protocol=tcp startport={diagnosis.Port} numberofports=1 store=persistent",
                        "net start winnat"
                    ])));
        }

        if (diagnosis is not null && !isElevated && HasAccessDeniedDatum(diagnosis))
        {
            warnings.Add(new SystemHealthWarning(
                "NOT_ELEVATED",
                "Warning.NotElevated.Title",
                "Warning.NotElevated.Detail",
                null,
                RemediationPlanner.CreateRelaunchElevated()));
        }

        if (diagnosis is not null && diagnosis.Warnings.Any(w => w.Id == "PORT_IN_TIME_WAIT"))
            warnings.Add(diagnosis.Warnings.First(w => w.Id == "PORT_IN_TIME_WAIT"));

        return warnings;
    }

    private static bool HasAccessDeniedDatum(PortDiagnosis diagnosis) =>
        diagnosis.Probes.Any(p => p.NativeErrorCode == 10013)
        || diagnosis.Verdict is PortVerdict.BlockedByExclusion
            or PortVerdict.BlockedByReservation
            or PortVerdict.BlockedPrivileged;
}
