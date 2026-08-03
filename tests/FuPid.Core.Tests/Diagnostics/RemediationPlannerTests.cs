using FuPid.Core.Diagnostics;
using FuPid.Core.Model;
using Xunit;

namespace FuPid.Core.Tests.Diagnostics;

public sealed class RemediationPlannerTests
{
  private readonly RemediationPlanner _planner = new();

  [Fact]
  public void Plan_service_hosting_pid_offers_STOP_SERVICE_before_KILL_PROCESS()
  {
    var svc = new ServiceInfo("W3SVC", "World Wide Web Publishing Service", "Running", 1234, true, "Auto");
    var proc = new ProcessInfo(
      1234, "svchost", null, null, null, null, null, null, null, null, false, null, false, null,
      [svc]);

    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess,
      processes: [proc]);

    var options = _planner.Plan(diagnosis).ToList();
    var stopIndex = options.FindIndex(o => o.Id == "STOP_SERVICE");
    var killIndex = options.FindIndex(o => o.Id == "KILL_PROCESS");

    Assert.True(stopIndex >= 0);
    Assert.True(killIndex >= 0);
    Assert.True(stopIndex < killIndex);
  }

  [Fact]
  public void Plan_non_administered_exclusion_offers_RESTART_WINNAT_not_DELETE_EXCLUSION()
  {
    var exclusion = new ExcludedPortRange(PortProtocol.Tcp, false, 8283, 8283, false);
    var diagnosis = MakeDiagnosis(
      PortVerdict.BlockedByExclusion,
      exclusions: [exclusion]);

    var options = _planner.Plan(diagnosis);

    Assert.Contains(options, o => o.Id == "RESTART_WINNAT");
    Assert.DoesNotContain(options, o => o.Id == "DELETE_EXCLUSION");
  }

  [Fact]
  public void Plan_administered_exclusion_offers_DELETE_EXCLUSION()
  {
    var exclusion = new ExcludedPortRange(PortProtocol.Tcp, false, 50000, 50059, true);
    var diagnosis = MakeDiagnosis(
      PortVerdict.BlockedByExclusion,
      exclusions: [exclusion],
      port: 50000);

    var options = _planner.Plan(diagnosis);

    Assert.Contains(options, o => o.Id == "DELETE_EXCLUSION");
  }

  [Fact]
  public void Plan_hard_blocked_process_does_not_offer_kill()
  {
    var proc = new ProcessInfo(
      4, "System", null, null, null, null, null, null, null, null, false, null, false, null, []);

    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess,
      processes: [proc]);

    var options = _planner.Plan(diagnosis);

    Assert.DoesNotContain(options, o => o.Id == "KILL_PROCESS");
    Assert.DoesNotContain(options, o => o.Id == "KILL_PROCESS_TREE");
  }

  private static PortDiagnosis MakeDiagnosis(
    PortVerdict verdict,
    int port = 8283,
    IReadOnlyList<ProcessInfo>? processes = null,
    IReadOnlyList<ExcludedPortRange>? exclusions = null) =>
    new(
      port,
      PortProtocol.Tcp,
      verdict,
      DateTimeOffset.UtcNow,
      TimeSpan.Zero,
      true,
      [],
      [],
      processes ?? [],
      [],
      exclusions ?? [],
      [],
      [],
      false,
      null,
      false,
      [],
      [],
      []);
}
