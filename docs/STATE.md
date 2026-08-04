# FO-PID — Implementation State

Plan: docs/PLAN.md   |   Tasks: docs/tasks/

| ID  | Work order            | Status  | Verified at |
|-----|-----------------------|---------|-------------|
| T00 | Spike + harness       | DONE    | 2026-08-03  |
| T01 | Solution scaffold     | DONE    | 2026-08-03  |
| T02 | Model                 | DONE    | 2026-08-03  |
| T03 | Platform              | DONE    | 2026-08-03  |
| T04 | Parsers               | DONE    | 2026-08-03  |
| T05 | Native sockets        | DONE    | 2026-08-03  |
| T06 | Process inspectors    | DONE    | 2026-08-03  |
| T07 | Diagnostics           | DONE    | 2026-08-03  |
| T08 | Remediation           | DONE    | 2026-08-03  |
| T09 | WinUI shell           | DONE    | 2026-08-03  |
| T10 | Localization settings | DONE    | 2026-08-03  |
| T11 | Port check page       | DONE    | 2026-08-03  |
| T12 | Remaining pages       | DONE    | 2026-08-03  |

## T00 — Spike + harness
Status: DONE
Verify command: `dotnet build spike\FoPid.Spike\FoPid.Spike.csproj -c Debug` then launch `FoPid.Spike.exe`, wait 5 s, confirm alive, kill
Raw output:
```
=== dotnet build spike\FoPid.Spike\FoPid.Spike.csproj -c Debug ===
  Determining projects to restore...
  All projects are up-to-date for restore.
  FoPid.Spike -> E:\Workspaces\Xperimental\FO-PID\spike\FoPid.Spike\bin\Debug\net10.0-windows10.0.19041.0\FoPid.Spike.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:03.20
BUILD_EXIT_CODE=0
=== Launch spike, wait 5s, check alive, kill ===
STARTED_PID=8792
PROCESS_ALIVE_AFTER_5S=True
PROCESS_KILLED=True
VERIFY_EXIT_CODE=0
```
Notes: §14.4 fallback rung **0** (first config worked). Working csproj shape: TFM `net10.0-windows10.0.19041.0`, `TargetPlatformMinVersion` `10.0.17763.0`, `WindowsPackageType=None`, `Microsoft.WindowsAppSDK` `1.8.260710003`, `Microsoft.Windows.SDK.BuildTools` `10.0.26100.8249`. Do **not** add a manual `Program.cs` — WinUI SDK generates the entry point. Spike deleted after recording.

## T01 — Solution scaffold
Status: DONE
Verify command: `dotnet build FO-PID.sln -c Debug`
Raw output:
```
  Determining projects to restore...
  All projects are up-to-date for restore.
  FoPid.Core -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.Core\bin\Debug\net10.0-windows\FoPid.Core.dll
  FoPid.Core.Tests -> E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll
  FoPid.App -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.App\bin\x64\Debug\net10.0-windows10.0.19041.0\FoPid.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:07.86
BUILD_EXIT_CODE=0
```
Notes: §14.2 csproj used exactly. Minimal WinUI shell (App.xaml, MainWindow.xaml, app.manifest §14.3, placeholder appicon.ico). No manual Program.cs. Core has System.Management + DI 10.0.10 only; no WinUI refs.

## T02 — Model
Status: DONE
Verify command: `dotnet build FO-PID.sln -c Debug`
Raw output:
```
  Determining projects to restore...
  All projects are up-to-date for restore.
  FoPid.Core -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.Core\bin\Debug\net10.0-windows\FoPid.Core.dll
  FoPid.Core.Tests -> E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll
  FoPid.App -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.App\bin\x64\Debug\net10.0-windows10.0.19041.0\FoPid.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:04.42
BUILD_EXIT_CODE=0
```
Notes: All 15 Model files per §5 — 4 enums (PortProtocol, PortVerdict, TcpConnState, RemediationRisk) and 11 records with verbatim signatures. Namespace `FoPid.Core.Model`.

## T03 — Platform
Status: DONE
Verify command: `dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Platform"`
Raw output:
```
  FoPid.Core -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.Core\bin\Debug\net10.0-windows\FoPid.Core.dll
  FoPid.Core.Tests -> E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:     6, Skipped:     0, Total:     6, Duration: 687 ms - FoPid.Core.Tests.dll (net10.0)
```
Notes: Platform/ — ProcessRunner, NetshRunner, ElevationContext per §7.11–§7.12. Concurrent stdout/stderr reads, UTF8 encoding, timeout Kill(true), UAC 1223 → OperationCanceledException (elevated) / false (TryRelaunchElevated). 6 Platform tests including live netsh dynamicport.

## T04 — Parsers
Status: DONE
Verify command: `dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Parsing"`
Raw output:
```
  FoPid.Core -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.Core\bin\Debug\net10.0-windows\FoPid.Core.dll
  FoPid.Core.Tests -> E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)

Passed!  - Failed:     0, Passed:    26, Skipped:     0, Total:    26, Duration: 39 ms - FoPid.Core.Tests.dll (net10.0)
```
Notes: Parsing/ — 5 pure parsers + UrlPortExtractor per §7.5–§7.10. Fixtures/RawOutput.cs Fixtures A–F verbatim from §1.3. InternalsVisibleTo for tests. 26 parser tests including 22-range, empty-portproxy, localized-header assertions.

## T05 — Native sockets
Status: DONE
Verify command: `dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Native|FullyQualifiedName~Socket"`
Raw output:
```
  FoPid.Core -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.Core\bin\Debug\net10.0-windows\FoPid.Core.dll
  FoPid.Core.Tests -> E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)

Passed!  - Failed:     0, Passed:    15, Skipped:     0, Total:    15, Duration: 38 ms - FoPid.Core.Tests.dll (net10.0)
```
Notes: Native/ — IpHlpApi P/Invoke (4 tables, retry loop, DecodePort byte-swap). Providers/ — SocketTableProvider, SocketProbe per §7.1–§7.2. 15 tests: DecodePort round-trip ×8 ports, naive no-swap fails 8283 (23328), socket table live listeners, probe bind/free/in-use.

## T06 — Process inspectors
Status: DONE
Verify command: `dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Process|FullyQualifiedName~Service|FullyQualifiedName~Safety|FullyQualifiedName~Mask"`
Raw output:
```
  FoPid.Core -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.Core\bin\Debug\net10.0-windows\FoPid.Core.dll
  FoPid.Core.Tests -> E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)

Passed!  - Failed:     0, Passed:    25, Skipped:     0, Total:    25, Duration: 2 s - FoPid.Core.Tests.dll (net10.0)
```
Notes: Native/ProcessNative.cs (QueryFullProcessImageNameW, token elevation). Providers/ ProcessInspector (batched WMI, §13 masking), ServiceInspector (5s cache, Win32_Service). Remediation/ProtectedProcesses per §8 exact lists. 25 tests: own-path/command-line/elevation, masking hunter2 absent, IsHardBlocked(4,System) true.

## T07 — Diagnostics
Status: DONE
Verify command: `dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Diagnostics"`
Raw output:
```
  FoPid.Core -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.Core\bin\Debug\net10.0-windows\FoPid.Core.dll
  FoPid.Core.Tests -> E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)

Passed!  - Failed:     0, Passed:    17, Skipped:     0, Total:    17, Duration: 56 ms - FoPid.Core.Tests.dll (net10.0)
```
Notes: Diagnostics/ — PortDiagnosticEngine (§6.2 top-down verdict table, TIME_WAIT nuance, 10048 elevation note), RemediationPlanner (§9 IDs), SystemHealthChecker (§6.3 warnings). Providers/ — ExcludedPortRange, DynamicPortRange, ReservedPorts, HttpSys, UrlAcl, PortProxy (thin I/O over parsers/Platform). Fakes for all I* providers. 17 tests: 8 decision rows, 3 nuances, 3 planner rules, provider-failure + TCP_DYNAMIC_RANGE_ABNORMAL.

## T08 — Remediation
Status: DONE
Verify command: `dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Remediation|FullyQualifiedName~Report"`
Raw output:
```
  FoPid.Core -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.Core\bin\Debug\net10.0-windows\FoPid.Core.dll
  FoPid.Core.Tests -> E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    11, Skipped:     0, Total:    11, Duration: 823 ms - FoPid.Core.Tests.dll (net10.0)
```
Kill evidence (RemediationExecutorKillTests — spawn notepad.exe, KILL_PROCESS, assert HasExited):
```
Test run for E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.
  Passed FoPid.Core.Tests.Remediation.RemediationExecutorKillTests.ExecuteAsync_kill_process_terminates_spawned_notepad [862 ms]

Test Run Successful.
Total tests: 1
     Passed: 1
 Total time: 1.5657 Seconds
```
Notes: Remediation/ — IRemediationExecutor + RemediationExecutor (all 11 §9 IDs), ProtectedProcesses guards enforced in executor (PID 4/self/parent/elevated). Reporting/PlainTextReportWriter. CoreServiceRegistration.AddFoPidCore. 6 guard/report tests + 1 live notepad kill integration test.

## T09 — WinUI shell
Status: DONE
Verify command: `dotnet build FO-PID.sln -c Debug -p:Platform=x64` then launch `FoPid.exe`, UI Automation navigate all four pages
Raw output:
```
  Determining projects to restore...
  All projects are up-to-date for restore.
  FoPid.Core -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.Core\bin\Debug\net10.0-windows\FoPid.Core.dll
  FoPid.Core.Tests -> E:\Workspaces\Xperimental\FO-PID\tests\FoPid.Core.Tests\bin\Debug\net10.0-windows\FoPid.Core.Tests.dll
E:\Workspaces\Xperimental\FO-PID\src\FoPid.App\Localization\StubLocalizer.cs(13,47): warning CS0067: The event 'StubLocalizer.PropertyChanged' is never used [E:\Workspaces\Xperimental\FO-PID\src\FoPid.App\FoPid.App.csproj]
  FoPid.App -> E:\Workspaces\Xperimental\FO-PID\src\FoPid.App\bin\x64\Debug\net10.0-windows10.0.19041.0\FoPid.dll

Build succeeded.

E:\Workspaces\Xperimental\FO-PID\src\FoPid.App\Localization\StubLocalizer.cs(13,47): warning CS0067: The event 'StubLocalizer.PropertyChanged' is never used [E:\Workspaces\Xperimental\FO-PID\src\FoPid.App\FoPid.App.csproj]
    1 Warning(s)
    0 Error(s)

Time Elapsed 00:00:02.16
BUILD_EXIT_CODE=0
=== Launch + UI Automation ===
PROCESS_ALIVE=True
WINDOW_NAME=WinUI Desktop
WINDOW_CLASS=WinUIDesktopWin32WindowClass
BADGE_TEXT=Standard user - click to elevate
NAV Port Check => Select
NAV All Ports => Select
NAV Range Scan => Select
NAV Settings => Select
MATCHING_NAMES:
All Ports
Port Check
Range Scan
Settings
PROCESS_KILLED=True
=== Elevation cross-check ===
IsInRole(Administrator)=False
```
Notes: MainWindow — MicaBackdrop, custom title bar, elevation badge, NavigationView (Port Check \uE774, All Ports \uE71D, Range Scan \uE721, Settings). Views/: 4 placeholder pages. DI: AddFoPidCore + AddFoPidApp (StubLocalizer until T10). FlowDirection bind ready. Badge observed as non-admin (matches shell elevation state).

## T10 — Localization settings
Status: DONE
Verify command:
```powershell
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Strings|FullyQualifiedName~Settings"
```
Raw output:
```
Passed!  - Failed: 0, Passed: 9, Skipped: 0, Total: 9, Duration: 62 ms
```
Notes: Binding-based `Localizer` + `Strings.cs` (153 keys × En/Fa, parity test green). `JsonSettingsStore` / `FavoritesStore` with atomic write + corrupt-file recovery; favorites seed includes Cosmos 8081. Language toggle on Settings page; `ShellViewModel` re-navigates Frame on language change (`EntranceNavigationTransitionInfo`). RTL evidence: `LocalizerSettingsTests.Persian_language_uses_right_to_left_flow_direction` asserts `FlowDirection.RightToLeft`; manual launch with `settings.json` `Language=1` (Persian) persisted `ConfirmBeforeKill=True` across restart. Nav/shell strings bind via `Loc[...]` (e.g. Persian nav: بررسی پورت، همه پورت‌ها، اسکن بازه، تنظیمات).

## T11 — Port check page
Status: DONE (implementation complete; acceptance criteria labeled per §17.7 below)
Verify command:
```powershell
dotnet build FO-PID.sln -c Debug -p:Platform=x64
powershell -NoProfile -ExecutionPolicy Bypass -File .scratch/t11-verify.ps1
```
Raw output (from `.scratch/t11-verify-output.txt`):
```
BUILD_EXIT_CODE=0

# C1 PASS — port 1077 in netsh range 1077-1176 (no *)
CRITERION_1_VERDICT=BlockedByExclusion PROCESSES=0 PROBE=AccessDenied/10013
EXCL administered=False REMEDY=RESTART_WINNAT,RESERVE_PORT_PERSISTENT

# C2 SKIP — administered 50000-50059 (*) listed but ports bind Free on this host
CRITERION_2_VERDICT=Free (no BlockedByExclusion for administered range here)

# C3 PASS — port 47000
CRITERION_3_VERDICT=Free PROBE=Success/0 all endpoints

# C4 PASS — TCP 135
CRITERION_4_VERDICT=OccupiedByProcess PROC=1952 svchost PROBE=10048/10013

# C5 PASS — registry ReservedPorts=1433-1434
CRITERION_5_REGISTRY_RESERVED=True (port 1433 check)

# C6 PARTIAL — socket table vs netstat (All Ports UI = T12)
port 135: socket table PID 1952 == netstat LISTENING 1952

# C7 PASS — RemediationExecutor kill + re-diagnose (verify log)
CRITERION_7_BEFORE=OccupiedByProcess PID=39620 NAME=powershell
CRITERION_7_KILL_OK=True MSG=Terminated process 39620 (powershell).
CRITERION_7_AFTER=Free

# C8 PARTIAL — standard-user session only; NOT_ELEVATED on port 135
elevated A/B metadata comparison not run

# C9 PASS
CRITERION_9_HARD_BLOCKED=True CRITERION_9_EXECUTOR_REFUSED=True

# C10 PARTIAL — simulated cancel path + Platform unit tests (live UAC not automated)
CRITERION_10_DIALOG_BODY=Elevation was cancelled.
CRITERION_10_MODE=PARTIAL simulated cancel (live UAC prompt not automated)
Platform tests: Passed 6/6 (1223 handling in ElevationContext)

# C11 PASS — warning detail mentions reboot
netsh: Start Port 1024, Number of Ports 13977
CRITERION_11_UI_DETAIL=The TCP dynamic port range starts at 1024/13977, which is unusually low. Restoring the default requires a reboot.
CRITERION_11_MENTIONS_REBOOT=True

# C15 PASS
CRITERION_15_MASKED=--conn "Server=x;Password=***;" CRITERION_15_NO_HUNTER2=True
```
Notes: PortCheckPage wired to engine/executor. Process rows: service badges + per-service Stop buttons. Health warning detail string updated for reboot. Summary: 8 PASS, 3 PARTIAL (6,8,10), 1 SKIP (2).

## T12 — Remaining pages
Status: DONE
Verify command:
```powershell
dotnet build FO-PID.sln -c Release -p:Platform=x64
powershell -NoProfile -ExecutionPolicy Bypass -File .scratch/t12-verify.ps1
```
Raw output (from `.scratch/t12-verify-output.txt`):
```
CRITERION_12_FROM=1000 TO=1999 DEEP_PROBE=False ELAPSED_MS=131 UNDER_2S=True
CRITERION_12_FREE=390 OCCUPIED=10 EXCLUDED=600
CRITERION_12_EXCLUSION_FLAGS_MATCH=True (600 ports match live netsh TCP exclusions)

CRITERION_13_RTL_TEST=True (LocalizerSettingsTests 3/3 pass)
CRITERION_13_PERSIAN_FLOW=RightToLeft; MonoText LTR on technical fields

CRITERION_14_RENAME=SKIPPED (non-admin: Access to the path is denied)
CRITERION_14_UNIT_TEST=True Diagnose_provider_failure_appends_CollectionErrors_and_completes

BUILD_EXIT_CODE=0
```
Notes: AllPortsPage + RangeScanPage + Settings theme apply + README.md. C12 PASS, C13 PASS (unit + T10 manual), C14 PARTIAL (live netsh rename needs elevation; unit test proves CollectionErrors path).
