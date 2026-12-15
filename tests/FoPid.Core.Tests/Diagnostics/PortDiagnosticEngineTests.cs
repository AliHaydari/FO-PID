using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using Xunit;

namespace FoPid.Core.Tests.Diagnostics;

public sealed class PortDiagnosticEngineTests
{
  private const int Port = 8283;

  [Fact]
  public async Task Diagnose_pid4_with_http_sys_registration_returns_OccupiedByHttpSys()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, "0.0.0.0", Port, null, 0, TcpConnState.Listen, 4, false)
    ];
    h.HttpSys.Registrations = [
      new HttpSysRegistration(4892, "<?>", ["GameSDK Service"], ["http://+:8283/"])
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.OccupiedByHttpSys, result.Verdict);
  }

  [Fact]
  public async Task Diagnose_http_sys_named_queue_adds_Iis_owner_hint()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, "0.0.0.0", Port, null, 0, TcpConnState.Listen, 4, false)
    ];
    h.HttpSys.Registrations = [
      new HttpSysRegistration(5120, "w3wp.exe", [], ["HTTP://*:8283/"], "DefaultAppPool")
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    var hint = Assert.Single(result.OwnerHints);
    Assert.Equal(OwnerKind.Iis, hint.Kind);
    Assert.Equal("DefaultAppPool", hint.Name);
    Assert.Equal("HTTP://*:8283/", hint.Detail);
  }

  [Fact]
  public async Task Diagnose_tcp_listen_row_returns_OccupiedByProcess()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, "0.0.0.0", Port, null, 0, TcpConnState.Listen, 12345, false)
    ];
    h.ProcessInspector.Processes[12345] = MakeProcess(12345, "dotnet");

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.OccupiedByProcess, result.Verdict);
    Assert.Single(result.Processes);
  }

  [Fact]
  public async Task Diagnose_offers_kill_only_for_the_listener_not_for_a_client_on_the_same_local_port()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, "0.0.0.0", Port, null, 0, TcpConnState.Listen, 111, false),
      new SocketOwner(PortProtocol.Tcp, "::1", Port, "::1", 443, TcpConnState.Established, 222, true)
    ];
    h.ProcessInspector.Processes[111] = MakeProcess(111, "server");
    h.ProcessInspector.Processes[222] = MakeProcess(222, "browser");

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(2, result.Processes.Count);
    var kills = result.Remediations.Where(r => r.Id is "KILL_PROCESS" or "KILL_PROCESS_TREE").ToList();
    Assert.All(kills, k => Assert.Contains("PID 111", k.Argument));
    Assert.Equal(2, kills.Count);
  }

  [Fact]
  public async Task Diagnose_udp_rows_still_count_as_kill_targets()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Udp, "0.0.0.0", Port, null, 0, TcpConnState.Listen, 333, false)
    ];
    h.ProcessInspector.Processes[333] = MakeProcess(333, "udpapp");

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Udp, CancellationToken.None);

    Assert.Contains(result.Remediations, r => r.Id == "KILL_PROCESS" && r.Argument!.Contains("PID 333"));
  }

  [Fact]
  public async Task Diagnose_firewall_block_adds_warning_and_hints_are_exposed()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, "0.0.0.0", Port, null, 0, TcpConnState.Listen, 12345, false)
    ];
    h.ProcessInspector.Processes[12345] = MakeProcess(12345, "dotnet");
    h.Firewall.Info = new(FirewallStatus.NoRuleDefaultBlock, "Public", true, [], null);
    h.Owners.Hints = [new OwnerHint(OwnerKind.Docker, "web", null)];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Contains(result.Warnings, w => w.Id == "FIREWALL_INBOUND_BLOCKED");
    Assert.Equal(FirewallStatus.NoRuleDefaultBlock, result.Firewall?.Status);
    Assert.Single(result.OwnerHints);
  }

  [Fact]
  public async Task Diagnose_udp_row_returns_OccupiedByProcess()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Udp, "0.0.0.0", Port, null, 0, TcpConnState.Listen, 9999, false)
    ];
    h.ProcessInspector.Processes[9999] = MakeProcess(9999, "myapp");

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Udp, CancellationToken.None);

    Assert.Equal(PortVerdict.OccupiedByProcess, result.Verdict);
  }

  [Fact]
  public async Task Diagnose_matching_portproxy_returns_OccupiedByPortProxy()
  {
    var h = new DiagnosticTestHarness();
    h.PortProxies.Entries = [
      new PortProxyEntry("v4tov4", "0.0.0.0", Port, "172.17.0.2", Port)
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.OccupiedByPortProxy, result.Verdict);
    Assert.Single(result.MatchingPortProxies);
  }

  [Fact]
  public async Task Diagnose_udp_ignores_tcp_only_portproxy()
  {
    var h = new DiagnosticTestHarness();
    h.PortProxies.Entries = [
      new PortProxyEntry("v4tov4", "0.0.0.0", Port, "172.17.0.2", Port)
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Udp, CancellationToken.None);

    Assert.NotEqual(PortVerdict.OccupiedByPortProxy, result.Verdict);
    Assert.Empty(result.MatchingPortProxies);
    Assert.DoesNotContain(result.Remediations, r => r.Id.Contains("PORTPROXY", StringComparison.OrdinalIgnoreCase));
  }

  [Fact]
  public async Task Diagnose_udp_ignores_url_acl_on_the_same_port()
  {
    var h = new DiagnosticTestHarness();
    h.UrlAcls.Entries = [new UrlAclEntry($"http://+:{Port}/", Port, [])];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Udp, CancellationToken.None);

    Assert.Empty(result.MatchingUrlAcls);
  }

  [Fact]
  public async Task Diagnose_tcp_ignores_udp_exclusion_range()
  {
    var h = new DiagnosticTestHarness();
    h.Exclusions.Ranges = [
      new ExcludedPortRange(PortProtocol.Udp, false, Port, Port, false)
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Empty(result.MatchingExclusions);
  }

  [Fact]
  public async Task Diagnose_probe_10013_with_exclusion_returns_BlockedByExclusion()
  {
    var h = new DiagnosticTestHarness();
    h.Probe.ProbeAllResults = [
      new BindProbeResult(false, 10013, "AccessDenied", $"0.0.0.0:{Port}")
    ];
    h.Exclusions.Ranges = [
      new ExcludedPortRange(PortProtocol.Tcp, false, Port, Port, false)
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.BlockedByExclusion, result.Verdict);
    Assert.Empty(result.Processes);
  }

  [Fact]
  public async Task Diagnose_probe_10013_with_registry_reservation_returns_BlockedByReservation()
  {
    var h = new DiagnosticTestHarness();
    h.Probe.ProbeAllResults = [
      new BindProbeResult(false, 10013, "AccessDenied", $"0.0.0.0:{Port}")
    ];
    h.ReservedPorts.Ranges = [(Port, Port)];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.BlockedByReservation, result.Verdict);
    Assert.True(result.IsInRegistryReservedPorts);
  }

  [Fact]
  public async Task Diagnose_probe_10013_without_explanation_returns_BlockedPrivileged()
  {
    var h = new DiagnosticTestHarness();
    h.Probe.ProbeAllResults = [
      new BindProbeResult(false, 10013, "AccessDenied", $"0.0.0.0:{Port}")
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.BlockedPrivileged, result.Verdict);
  }

  [Fact]
  public async Task Diagnose_all_probes_succeed_no_rows_returns_Free()
  {
    var h = new DiagnosticTestHarness();
    h.Probe.ProbeAllResults = [
      new BindProbeResult(true, 0, "Success", $"0.0.0.0:{Port}"),
      new BindProbeResult(true, 0, "Success", $"[::]:{Port}"),
      new BindProbeResult(true, 0, "Success", $"127.0.0.1:{Port}")
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.Free, result.Verdict);
    Assert.Equal(3, result.Probes.Count);
  }

  [Fact]
  public async Task Diagnose_unmodeled_probe_failure_returns_Indeterminate()
  {
    var h = new DiagnosticTestHarness();
    h.Probe.ProbeAllResults = [
      new BindProbeResult(false, -1, "InvalidOperationException", $"0.0.0.0:{Port}")
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.Indeterminate, result.Verdict);
  }

  [Fact]
  public async Task Time_wait_cannot_override_a_failed_bind()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, "127.0.0.1", Port, "127.0.0.1", 9000, TcpConnState.TimeWait, 0, false)
    ];
    h.Probe.FailingPorts.Add(Port);
    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.OccupiedByProcess, result.Verdict);
    Assert.Empty(result.Processes);
  }

  [Fact]
  public async Task Diagnose_time_wait_only_returns_Free_with_PORT_IN_TIME_WAIT_warning()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, "127.0.0.1", Port, "127.0.0.1", Port, TcpConnState.TimeWait, 0, false)
    ];
    h.Probe.ProbeAllResults = [
      new BindProbeResult(true, 0, "Success", $"0.0.0.0:{Port}")
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.Free, result.Verdict);
    Assert.Contains(result.Warnings, w => w.Id == "PORT_IN_TIME_WAIT");
    Assert.DoesNotContain(result.Remediations, r => r.Id == "KILL_PROCESS");
  }

  [Fact]
  public async Task Diagnose_interface_specific_probe_results_reported_separately()
  {
    var h = new DiagnosticTestHarness();
    h.Probe.ProbeAllResults = [
      new BindProbeResult(false, 10048, "AddressAlreadyInUse", $"0.0.0.0:{Port}"),
      new BindProbeResult(true, 0, "Success", $"[::]:{Port}"),
      new BindProbeResult(true, 0, "Success", $"127.0.0.1:{Port}")
    ];
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, "127.0.0.1", Port, null, 0, TcpConnState.Listen, 5555, false)
    ];
    h.ProcessInspector.Processes[5555] = MakeProcess(5555, "listener");

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(3, result.Probes.Count);
    Assert.Contains(result.Probes, p => p.Endpoint.StartsWith("0.0.0.0") && p.NativeErrorCode == 10048);
    Assert.Contains(result.Probes, p => p.Endpoint.Contains("127.0.0.1") && p.Succeeded);
    Assert.Equal(PortVerdict.OccupiedByProcess, result.Verdict);
  }

  [Fact]
  public async Task Diagnose_probe_10048_no_socket_row_returns_OccupiedByProcess_with_elevation_note()
  {
    var h = new DiagnosticTestHarness();
    h.Probe.ProbeAllResults = [
      new BindProbeResult(false, 10048, "AddressAlreadyInUse", $"0.0.0.0:{Port}")
    ];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.OccupiedByProcess, result.Verdict);
    Assert.Contains(result.CollectionErrors, e => e.Contains("try running elevated"));
    Assert.Contains(result.Remediations, r => r.Id == "RELAUNCH_ELEVATED");
  }

  [Fact]
  public async Task Diagnose_provider_failure_appends_CollectionErrors_and_completes()
  {
    var h = new DiagnosticTestHarness();
    h.Exclusions.ThrowOnGet = new InvalidOperationException("netsh failed");

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Contains(result.CollectionErrors, e => e.Contains("Excluded port ranges"));
    Assert.Equal(PortVerdict.Free, result.Verdict);
  }

  [Fact]
  public async Task Diagnose_collection_budget_timeout_appends_error_and_completes()
  {
    var h = new DiagnosticTestHarness();
    h.Exclusions.SimulateBudgetTimeout = true;

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Contains(result.CollectionErrors, e => e.Contains("Excluded port ranges"));
    Assert.Equal(PortVerdict.Free, result.Verdict);
  }

  [Fact]
  public void SystemHealthChecker_abnormal_tcp_dynamic_range_emits_warning()
  {
    var checker = new SystemHealthChecker();
    var ranges = new DynamicPortRange[]
    {
      new(PortProtocol.Tcp, false, 1024, 13977)
    };

    var warnings = checker.Check(null, [], ranges, isElevated: true);

    Assert.Contains(warnings, w => w.Id == "TCP_DYNAMIC_RANGE_ABNORMAL");
    Assert.Equal("FIX_DYNAMIC_PORT_RANGE", warnings.First(w => w.Id == "TCP_DYNAMIC_RANGE_ABNORMAL").Fix?.Id);
  }

  [Fact]
  public void SystemHealthChecker_port_inside_dynamic_range_only_for_tcp()
  {
    var checker = new SystemHealthChecker();
    var diagnosis = new PortDiagnosis(
      Port,
      PortProtocol.Udp,
      PortVerdict.Free,
      DateTimeOffset.UtcNow,
      TimeSpan.Zero,
      true,
      [],
      [],
      [],
      [],
      [],
      [],
      [],
      false,
      new DynamicPortRange(PortProtocol.Tcp, false, 49152, 16384),
      true,
      [],
      [],
      []);

    var warnings = checker.Check(diagnosis, [], [], isElevated: true);

    Assert.DoesNotContain(warnings, w => w.Id == "PORT_INSIDE_DYNAMIC_RANGE");
  }

  [Fact]
  public async Task Diagnose_BlockedByReservation_offers_removing_only_this_port()
  {
    var h = new DiagnosticTestHarness();
    h.Probe.ProbeAllResults = [new BindProbeResult(false, 10013, "AccessDenied", $"0.0.0.0:{Port}")];
    h.ReservedPorts.Ranges = [(Port - 1, Port + 1)];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    var fix = result.Remediations.Single(r => r.Id == "REMOVE_RESERVED_PORT");
    Assert.Equal(Port.ToString(), fix.Argument);
    Assert.Empty(fix.EquivalentCommands);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task Diagnose_BlockedPrivileged_does_not_offer_unrelated_system_changes(bool elevated)
  {
    var h = new DiagnosticTestHarness { IsElevated = elevated };
    h.Probe.ProbeAllResults = [new BindProbeResult(false, 10013, "AccessDenied", $"0.0.0.0:{Port}")];

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.Equal(PortVerdict.BlockedPrivileged, result.Verdict);
    if (elevated)
      Assert.Empty(result.Remediations);
    else
      Assert.Equal("RELAUNCH_ELEVATED", Assert.Single(result.Remediations).Id);
  }

  [Theory]
  [InlineData("127.0.0.1")]
  [InlineData("::1")]
  public async Task Diagnose_loopback_only_listener_warns_without_firewall_warning_or_rule(string address)
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, address, Port, null, 0, TcpConnState.Listen, 12345, address.Contains(':'))
    ];
    h.ProcessInspector.Processes[12345] = MakeProcess(12345, "dotnet");
    h.Firewall.Info = new(FirewallStatus.NoRuleDefaultBlock, "Public", true, [], null);

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    var warning = Assert.Single(result.Warnings, w => w.Id == "LOOPBACK_ONLY");
    Assert.Equal(Port.ToString(), warning.DetailArgument);
    Assert.DoesNotContain(result.Warnings, w => w.Id == "FIREWALL_INBOUND_BLOCKED");
    Assert.DoesNotContain(result.Remediations, r => r.Id == "ADD_FIREWALL_RULE");
  }

  [Fact]
  public async Task Diagnose_listener_on_any_address_is_not_loopback_only_and_offers_firewall_rule()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Tcp, "127.0.0.1", Port, null, 0, TcpConnState.Listen, 12345, false),
      new SocketOwner(PortProtocol.Tcp, "0.0.0.0", Port, null, 0, TcpConnState.Listen, 12345, false)
    ];
    h.ProcessInspector.Processes[12345] = MakeProcess(12345, "dotnet") with { ExecutablePath = @"C:\app\dotnet.exe" };
    h.Firewall.Info = new(FirewallStatus.NoRuleDefaultBlock, "Public", true, [], null);

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Tcp, CancellationToken.None);

    Assert.DoesNotContain(result.Warnings, w => w.Id == "LOOPBACK_ONLY");
    Assert.Contains(result.Warnings, w => w.Id == "FIREWALL_INBOUND_BLOCKED");
    Assert.Contains(result.Remediations, r => r.Id == "ADD_FIREWALL_RULE");
  }

  [Fact]
  public async Task Diagnose_udp_loopback_rows_count_as_listeners_for_loopback_only()
  {
    var h = new DiagnosticTestHarness();
    h.SocketTable.Sockets = [
      new SocketOwner(PortProtocol.Udp, "127.0.0.1", Port, null, 0, TcpConnState.Listen, 12345, false)
    ];
    h.ProcessInspector.Processes[12345] = MakeProcess(12345, "dotnet");

    var result = await h.CreateEngine().DiagnoseAsync(Port, PortProtocol.Udp, CancellationToken.None);

    Assert.Contains(result.Warnings, w => w.Id == "LOOPBACK_ONLY");
  }

  private static ProcessInfo MakeProcess(int pid, string name) =>
    new(pid, name, null, null, null, null, null, null, null, null, false, null, false, null, []);
}
