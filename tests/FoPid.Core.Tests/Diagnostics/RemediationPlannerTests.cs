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
      PortVerdict.OccupiedByProcess, port: 8080,
      processes: [proc],
      sockets: [Listener("0.0.0.0", pid: 1234)]);

    var options = _planner.Plan(diagnosis).ToList();
    var stopIndex = options.FindIndex(o => o.Id == "STOP_SERVICE");
    var killIndex = options.FindIndex(o => o.Id == "KILL_PROCESS");

    Assert.True(stopIndex >= 0);
    Assert.True(killIndex >= 0);
    Assert.True(stopIndex < killIndex);
  }

  [Fact]
  public void Plan_http_sys_offers_kill_for_the_url_registrant_but_not_for_other_processes()
  {
    var registrant = new ProcessInfo(
      4892, "selfhost", null, null, null, null, null, null, null, null, false, null, false, null, []);
    var other = registrant with { ProcessId = 5000, Name = "client" };
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByHttpSys, port: 8080,
      processes: [registrant, other],
      sockets: [Listener("0.0.0.0", pid: 4)]) with
    {
      HttpSysRegistrations = [new HttpSysRegistration(4892, "selfhost", [], ["http://+:8080/"])]
    };

    var killPids = _planner.Plan(diagnosis)
      .Where(o => o.Id is "KILL_PROCESS" or "KILL_PROCESS_TREE")
      .Select(o => o.Argument)
      .ToList();

    Assert.Equal(2, killPids.Count);
    Assert.All(killPids, a => Assert.Contains("PID 4892", a));
    Assert.True(RemediationPlanner.IsKillTarget(diagnosis, 4892));
    Assert.False(RemediationPlanner.IsKillTarget(diagnosis, 5000));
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

  [Fact]
  public void RemoveReservedPort_offers_only_the_live_registry_action()
  {
    var option = RemediationPlanner.CreateRemoveReservedPort(1005);

    Assert.Equal("REMOVE_RESERVED_PORT", option.Id);
    Assert.Equal("1005", option.Argument);
    Assert.Empty(option.EquivalentCommands);
    Assert.True(option.RequiresElevation);
    Assert.True(option.RequiresReboot);
    Assert.Equal(RemediationRisk.Medium, option.Risk);
  }

  [Fact]
  public void RemovePort_keeps_other_entries_in_order_and_drops_a_one_port_range()
  {
    Assert.Equal(["10-20", "30-40", "45-49", "51-55"],
      RemediationPlanner.RemovePort(["10-20", "50-50", "30-40", "45-55"], 50));
  }

  [Theory]
  [InlineData(10, new[] { "11-20" })]                     // start
  [InlineData(15, new[] { "10-14", "16-20" })]            // middle
  [InlineData(20, new[] { "10-19" })]                     // end
  public void RemovePort_splits_the_matching_range(int port, string[] expected) =>
    Assert.Equal(expected, RemediationPlanner.RemovePort(["10-20"], port));

  [Fact]
  public void RemovePort_drops_a_one_port_range()
  {
    Assert.Empty(RemediationPlanner.RemovePort(["50-50"], 50));
  }

  [Fact]
  public void RemovePort_keeps_unparseable_and_non_matching_entries_verbatim_in_order()
  {
    string[] entries = ["abc", " 10 - 20", "30-40", "7", "45-55", "99999-100000"];

    Assert.Equal(
      ["abc", " 10 - 20", "30-40", "7", "45-49", "51-55", "99999-100000"],
      RemediationPlanner.RemovePort(entries, 50));
  }

  [Fact]
  public void RemovePort_trims_whitespace_when_matching_and_splits_every_matching_entry()
  {
    Assert.Equal(
      ["10-14", "16-20", "5-14", "16-30"],
      RemediationPlanner.RemovePort([" 10-20 ", "5-30"], 15));
  }

  [Fact]
  public void RemovePort_without_a_match_returns_the_same_entries()
  {
    string[] entries = ["10-20", "x"];

    Assert.Equal(entries, RemediationPlanner.RemovePort(entries, 99));
  }

  [Fact]
  public void Plan_BlockedPrivileged_offers_only_relaunch_when_not_elevated()
  {
    var options = _planner.Plan(MakeDiagnosis(PortVerdict.BlockedPrivileged, wasElevated: false));

    Assert.Equal("RELAUNCH_ELEVATED", Assert.Single(options).Id);
  }

  [Fact]
  public void Plan_BlockedPrivileged_offers_no_system_change_when_elevated()
  {
    var options = _planner.Plan(MakeDiagnosis(PortVerdict.BlockedPrivileged));

    Assert.Empty(options);
  }

  [Theory]
  [InlineData(PortProtocol.Tcp, "TCP")]
  [InlineData(PortProtocol.Udp, "UDP")]
  public void Plan_adds_firewall_rule_when_no_rule_and_default_block(PortProtocol protocol, string proto)
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, protocol: protocol, port: 8080,
      processes: [Proc(1, "server", path: @"C:\server.exe")],
      sockets: [Listener("0.0.0.0", protocol)],
      firewall: FirewallStatus.NoRuleDefaultBlock);

    var rule = _planner.Plan(diagnosis).Single(o => o.Id == "ADD_FIREWALL_RULE");

    Assert.Equal(
      $"netsh advfirewall firewall add rule name=\"FO-PID {proto} 8080\" dir=in action=allow protocol={proto} localport=8080 program=\"C:\\server.exe\" profile=public",
      Assert.Single(rule.EquivalentCommands));
    Assert.True(rule.RequiresElevation);
    Assert.Equal(RemediationRisk.Medium, rule.Risk);
  }

  [Fact]
  public void Plan_scopes_firewall_rule_to_the_program_and_profiles()
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, port: 8080,
      processes: [Proc(7, "server", path: @"C:\app\server.exe")],
      sockets: [Listener("0.0.0.0", pid: 7), Listener("::", pid: 7)],
      firewall: FirewallStatus.NoRuleDefaultBlock, activeProfiles: "Domain, Private");

    var rule = _planner.Plan(diagnosis).Single(o => o.Id == "ADD_FIREWALL_RULE");

    Assert.Equal(
      "netsh advfirewall firewall add rule name=\"FO-PID TCP 8080\" dir=in action=allow protocol=TCP localport=8080 program=\"C:\\app\\server.exe\" profile=domain,private",
      Assert.Single(rule.EquivalentCommands));
  }

  [Fact]
  public void Plan_does_not_add_firewall_rule_when_listeners_have_different_paths()
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, port: 8080,
      processes: [Proc(7, "a", path: @"C:\a.exe"), Proc(8, "b", path: @"C:\b.exe")],
      sockets: [Listener("0.0.0.0", pid: 7), Listener("0.0.0.0", pid: 8)],
      firewall: FirewallStatus.NoRuleDefaultBlock);

    Assert.DoesNotContain(_planner.Plan(diagnosis), o => o.Id == "ADD_FIREWALL_RULE");
  }

  [Theory]
  [InlineData("")]
  [InlineData("Any")]
  public void Plan_does_not_add_firewall_rule_without_a_known_profile(string profiles)
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, port: 8080,
      processes: [Proc(1, "server", path: @"C:\server.exe")],
      sockets: [Listener("0.0.0.0")],
      firewall: FirewallStatus.NoRuleDefaultBlock, activeProfiles: profiles);

    Assert.DoesNotContain(_planner.Plan(diagnosis), o => o.Id == "ADD_FIREWALL_RULE");
  }

  [Fact]
  public void Plan_does_not_add_firewall_rule_without_a_program_path()
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, port: 8080,
      processes: [Proc(1, "server")], sockets: [Listener("0.0.0.0")],
      firewall: FirewallStatus.NoRuleDefaultBlock);

    Assert.DoesNotContain(_planner.Plan(diagnosis), o => o.Id == "ADD_FIREWALL_RULE");
  }

  [Fact]
  public void Plan_does_not_add_firewall_rule_without_any_listener_row()
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, sockets: [], firewall: FirewallStatus.NoRuleDefaultBlock);

    Assert.DoesNotContain(_planner.Plan(diagnosis), o => o.Id == "ADD_FIREWALL_RULE");
  }

  [Fact]
  public void Plan_does_not_add_firewall_rule_when_only_a_client_row_is_non_loopback()
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess,
      sockets:
      [
        Listener("127.0.0.1"),
        new SocketOwner(PortProtocol.Tcp, "10.0.0.5", 8080, "10.0.0.9", 443, TcpConnState.Established, 2, false)
      ],
      firewall: FirewallStatus.NoRuleDefaultBlock);

    Assert.DoesNotContain(_planner.Plan(diagnosis), o => o.Id == "ADD_FIREWALL_RULE");
  }

  [Theory]
  [InlineData(FirewallStatus.Blocked)]
  [InlineData(FirewallStatus.Allowed)]
  [InlineData(FirewallStatus.Unknown)]
  public void Plan_does_not_add_firewall_rule_for_other_firewall_states(FirewallStatus status)
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, sockets: [Listener("0.0.0.0")], firewall: status);

    Assert.DoesNotContain(_planner.Plan(diagnosis), o => o.Id == "ADD_FIREWALL_RULE");
  }

  [Fact]
  public void Plan_does_not_add_firewall_rule_for_loopback_only_listener()
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, sockets: [Listener("127.0.0.1")], firewall: FirewallStatus.NoRuleDefaultBlock);

    Assert.DoesNotContain(_planner.Plan(diagnosis), o => o.Id == "ADD_FIREWALL_RULE");
  }

  [Fact]
  public void Plan_offers_kill_and_stop_service_only_for_pids_owning_a_listener()
  {
    var svc = new ServiceInfo("Client", "Client service", "Running", 20, true, "Auto");
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, port: 8080,
      processes: [Proc(10, "server"), Proc(20, "client", services: svc)],
      sockets:
      [
        Listener("0.0.0.0", pid: 10),
        new SocketOwner(PortProtocol.Tcp, "::1", 8080, "::1", 443, TcpConnState.Established, 20, true)
      ]);

    var options = _planner.Plan(diagnosis);

    Assert.Equal(2, options.Count(o => o.Id is "KILL_PROCESS" or "KILL_PROCESS_TREE"));
    Assert.All(options.Where(o => o.Id is "KILL_PROCESS" or "KILL_PROCESS_TREE"), o =>
    {
      Assert.Contains("PID 10", o.Argument);
      Assert.Empty(o.EquivalentCommands);
    });
    Assert.DoesNotContain(options, o => o.Id == "STOP_SERVICE");
  }

  [Fact]
  public void Plan_udp_rows_count_as_listeners_for_kill()
  {
    var diagnosis = MakeDiagnosis(
      PortVerdict.OccupiedByProcess, port: 8080,
      protocol: PortProtocol.Udp,
      processes: [Proc(10, "udpapp")],
      sockets: [Listener("0.0.0.0", PortProtocol.Udp, pid: 10)]);

    Assert.Contains(_planner.Plan(diagnosis), o => o.Id == "KILL_PROCESS");
  }

  private static ProcessInfo Proc(int pid, string name, string? path = null, params ServiceInfo[] services) =>
    new(pid, name, path, null, null, null, null, null, null, null, false, null, false, null, services);

  private static SocketOwner Listener(string address, PortProtocol protocol = PortProtocol.Tcp, int pid = 1) =>
    new(protocol, address, 8080, null, 0, TcpConnState.Listen, pid, address.Contains(':'));

  private static PortDiagnosis MakeDiagnosis(
    PortVerdict verdict,
    int port = 8283,
    IReadOnlyList<ProcessInfo>? processes = null,
    IReadOnlyList<ExcludedPortRange>? exclusions = null,
    PortProtocol protocol = PortProtocol.Tcp,
    bool wasElevated = true,
    IReadOnlyList<SocketOwner>? sockets = null,
    FirewallStatus? firewall = null,
    string activeProfiles = "Public") =>
    new(
      port,
      protocol,
      verdict,
      DateTimeOffset.UtcNow,
      TimeSpan.Zero,
      wasElevated,
      [],
      sockets ?? [],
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
      [])
    {
      Firewall = firewall is { } status ? new FirewallInfo(status, activeProfiles, true, [], null) : null
    };
}
