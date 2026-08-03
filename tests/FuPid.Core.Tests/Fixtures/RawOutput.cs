namespace FuPid.Core.Tests.Fixtures;

/// <summary>Frozen string fixtures from PLAN.md §1.3 — do not edit to make parsers pass.</summary>
internal static class RawOutput
{
    /// <summary>Fixture A — netsh interface ipv4 show excludedportrange protocol=tcp</summary>
    public const string FixtureA_ExcludedPortRangeTcp =
"""
Protocol tcp Port Exclusion Ranges

Start Port    End Port
----------    --------
      1077        1176
      1177        1276
      1277        1376
      1477        1576
      1587        1686
      1687        1786
      5357        5357
      7006        7105
      7106        7205
      7206        7305
      7306        7405
      7406        7505
      7506        7605
      8283        8283
      9699        9798
      9799        9898
     10252       10252
     10254       10254
     11975       12074
     12075       12174
     27339       27339
     50000       50059     *

* - Administered port exclusions.
""";

    /// <summary>Fixture B — bind probe results, same machine, same moment</summary>
    public const string FixtureB_BindProbeResults =
"""
| Port | `netstat -ano` | `Socket.Bind()` outcome |
|------|----------------|-------------------------|
| 8283 | *nothing* | `SocketError.AccessDenied`, native **10013** |
| 27339 | *nothing* | `SocketError.AccessDenied`, native **10013** |
| 135 | RPC / System | `SocketError.AccessDenied`, native **10013** |
| 10305 | *nothing* | **bind OK — free** |
| 44311 | *nothing* | **bind OK — free** |
""";

    /// <summary>Fixture C — netsh int ipv4 show dynamicport tcp</summary>
    public const string FixtureC_DynamicPortTcp =
"""
Protocol tcp Dynamic Port Range
---------------------------------
Start Port      : 1024
Number of Ports : 13977
""";

    /// <summary>Fixture D — netsh http show servicestate view=requestq (excerpt)</summary>
    public const string FixtureD_HttpSysState =
"""
Snapshot of HTTP service state (Request Queue View):
-----------------------------------------------------

Request queue name: Request queue is unnamed.
    Version: 2.0
    State: Active
    Number of active processes attached: 1
    Processes:
        ID: 4892, image: <?>
        Services: GameSDK Service
        Tagged Service: GameSDK Service
    URL groups:
    URL group ID: FF00000C20000001
        State: Active
""";

    /// <summary>Fixture E — HKLM ReservedPorts registry value</summary>
    public const string FixtureE_ReservedPorts = "1433-1434";

    /// <summary>Fixture F — netsh interface portproxy show all (empty output)</summary>
    public const string FixtureF_PortProxyEmpty = "";
}
