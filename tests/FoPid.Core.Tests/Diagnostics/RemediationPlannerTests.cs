using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using Xunit;

namespace FoPid.Core.Tests.Diagnostics;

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

  [Fact]
  public void Plan_udp_exclusion_reserves_the_port_for_udp()
  {
    var exclusion = new ExcludedPortRange(PortProtocol.Udp, false, 8283, 8283, false);
    var diagnosis = MakeDiagnosis(
      PortVerdict.BlockedByExclusion,
      exclusions: [exclusion],
      protocol: PortProtocol.Udp);

    var reserve = _planner.Plan(diagnosis).Single(o => o.Id == "RESERVE_PORT_PERSISTENT");

    Assert.Equal(
      ["net stop winnat",
       "netsh int ipv4 add excludedportrange protocol=udp startport=8283 numberofports=1 store=persistent",
       "net start winnat"],
      reserve.EquivalentCommands);
  }

  [Fact]
  public void Plan_ipv6_exclusion_reserves_the_port_for_ipv6()
  {
    var exclusion = new ExcludedPortRange(PortProtocol.Tcp, true, 8283, 8283, false);
    var diagnosis = MakeDiagnosis(PortVerdict.BlockedByExclusion, exclusions: [exclusion]);

    var reserve = _planner.Plan(diagnosis).Single(o => o.Id == "RESERVE_PORT_PERSISTENT");

    Assert.Contains(reserve.EquivalentCommands, c => c.StartsWith("netsh int ipv6 add excludedportrange protocol=tcp", StringComparison.Ordinal));
    Assert.DoesNotContain(reserve.EquivalentCommands, c => c.StartsWith("netsh int ipv4", StringComparison.Ordinal));
  }

  private static PortDiagnosis MakeDiagnosis(
    PortVerdict verdict,
    int port = 8283,
    IReadOnlyList<ProcessInfo>? processes = null,
    IReadOnlyList<ExcludedPortRange>? exclusions = null,
    PortProtocol protocol = PortProtocol.Tcp) =>
    new(
      port,
      protocol,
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
