# FU-PID — Implementation State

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
| T12 | Remaining pages       | PENDING |             |

## T00 — Spike + harness
Status: DONE
Verify command: `dotnet build spike\FuPid.Spike\FuPid.Spike.csproj -c Debug` then launch `FuPid.Spike.exe`, wait 5 s, confirm alive, kill
Raw output:
```
=== dotnet build spike\FuPid.Spike\FuPid.Spike.csproj -c Debug ===
  Determining projects to restore...
  All projects are up-to-date for restore.
  FuPid.Spike -> E:\Workspaces\Xperimental\FU-PID\spike\FuPid.Spike\bin\Debug\net10.0-windows10.0.19041.0\FuPid.Spike.dll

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
Verify command: `dotnet build FU-PID.sln -c Debug`
Raw output:
```
  Determining projects to restore...
  All projects are up-to-date for restore.
  FuPid.Core -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.Core\bin\Debug\net10.0-windows\FuPid.Core.dll
  FuPid.Core.Tests -> E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll
  FuPid.App -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.App\bin\x64\Debug\net10.0-windows10.0.19041.0\FuPid.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:07.86
BUILD_EXIT_CODE=0
```
Notes: §14.2 csproj used exactly. Minimal WinUI shell (App.xaml, MainWindow.xaml, app.manifest §14.3, placeholder appicon.ico). No manual Program.cs. Core has System.Management + DI 10.0.10 only; no WinUI refs.

## T02 — Model
Status: DONE
Verify command: `dotnet build FU-PID.sln -c Debug`
Raw output:
```
  Determining projects to restore...
  All projects are up-to-date for restore.
  FuPid.Core -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.Core\bin\Debug\net10.0-windows\FuPid.Core.dll
  FuPid.Core.Tests -> E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll
  FuPid.App -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.App\bin\x64\Debug\net10.0-windows10.0.19041.0\FuPid.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:04.42
BUILD_EXIT_CODE=0
```
Notes: All 15 Model files per §5 — 4 enums (PortProtocol, PortVerdict, TcpConnState, RemediationRisk) and 11 records with verbatim signatures. Namespace `FuPid.Core.Model`.

## T03 — Platform
Status: DONE
Verify command: `dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Platform"`
Raw output:
```
  FuPid.Core -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.Core\bin\Debug\net10.0-windows\FuPid.Core.dll
  FuPid.Core.Tests -> E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:     6, Skipped:     0, Total:     6, Duration: 687 ms - FuPid.Core.Tests.dll (net10.0)
```
Notes: Platform/ — ProcessRunner, NetshRunner, ElevationContext per §7.11–§7.12. Concurrent stdout/stderr reads, UTF8 encoding, timeout Kill(true), UAC 1223 → OperationCanceledException (elevated) / false (TryRelaunchElevated). 6 Platform tests including live netsh dynamicport.

## T04 — Parsers
Status: DONE
Verify command: `dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Parsing"`
Raw output:
```
  FuPid.Core -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.Core\bin\Debug\net10.0-windows\FuPid.Core.dll
  FuPid.Core.Tests -> E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)

Passed!  - Failed:     0, Passed:    26, Skipped:     0, Total:    26, Duration: 39 ms - FuPid.Core.Tests.dll (net10.0)
```
Notes: Parsing/ — 5 pure parsers + UrlPortExtractor per §7.5–§7.10. Fixtures/RawOutput.cs Fixtures A–F verbatim from §1.3. InternalsVisibleTo for tests. 26 parser tests including 22-range, empty-portproxy, localized-header assertions.

## T05 — Native sockets
Status: DONE
Verify command: `dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Native|FullyQualifiedName~Socket"`
Raw output:
```
  FuPid.Core -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.Core\bin\Debug\net10.0-windows\FuPid.Core.dll
  FuPid.Core.Tests -> E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)

Passed!  - Failed:     0, Passed:    15, Skipped:     0, Total:    15, Duration: 38 ms - FuPid.Core.Tests.dll (net10.0)
```
Notes: Native/ — IpHlpApi P/Invoke (4 tables, retry loop, DecodePort byte-swap). Providers/ — SocketTableProvider, SocketProbe per §7.1–§7.2. 15 tests: DecodePort round-trip ×8 ports, naive no-swap fails 8283 (23328), socket table live listeners, probe bind/free/in-use.

## T06 — Process inspectors
Status: DONE
Verify command: `dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Process|FullyQualifiedName~Service|FullyQualifiedName~Safety|FullyQualifiedName~Mask"`
Raw output:
```
  FuPid.Core -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.Core\bin\Debug\net10.0-windows\FuPid.Core.dll
  FuPid.Core.Tests -> E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)

Passed!  - Failed:     0, Passed:    25, Skipped:     0, Total:    25, Duration: 2 s - FuPid.Core.Tests.dll (net10.0)
```
Notes: Native/ProcessNative.cs (QueryFullProcessImageNameW, token elevation). Providers/ ProcessInspector (batched WMI, §13 masking), ServiceInspector (5s cache, Win32_Service). Remediation/ProtectedProcesses per §8 exact lists. 25 tests: own-path/command-line/elevation, masking hunter2 absent, IsHardBlocked(4,System) true.

## T07 — Diagnostics
Status: DONE
Verify command: `dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Diagnostics"`
Raw output:
```
  FuPid.Core -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.Core\bin\Debug\net10.0-windows\FuPid.Core.dll
  FuPid.Core.Tests -> E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)

Passed!  - Failed:     0, Passed:    17, Skipped:     0, Total:    17, Duration: 56 ms - FuPid.Core.Tests.dll (net10.0)
```
Notes: Diagnostics/ — PortDiagnosticEngine (§6.2 top-down verdict table, TIME_WAIT nuance, 10048 elevation note), RemediationPlanner (§9 IDs), SystemHealthChecker (§6.3 warnings). Providers/ — ExcludedPortRange, DynamicPortRange, ReservedPorts, HttpSys, UrlAcl, PortProxy (thin I/O over parsers/Platform). Fakes for all I* providers. 17 tests: 8 decision rows, 3 nuances, 3 planner rules, provider-failure + TCP_DYNAMIC_RANGE_ABNORMAL.

## T08 — Remediation
Status: DONE
Verify command: `dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Remediation|FullyQualifiedName~Report"`
Raw output:
```
  FuPid.Core -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.Core\bin\Debug\net10.0-windows\FuPid.Core.dll
  FuPid.Core.Tests -> E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll
Test run for E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    11, Skipped:     0, Total:    11, Duration: 823 ms - FuPid.Core.Tests.dll (net10.0)
```
Kill evidence (RemediationExecutorKillTests — spawn notepad.exe, KILL_PROCESS, assert HasExited):
```
Test run for E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.
  Passed FuPid.Core.Tests.Remediation.RemediationExecutorKillTests.ExecuteAsync_kill_process_terminates_spawned_notepad [862 ms]

Test Run Successful.
Total tests: 1
     Passed: 1
 Total time: 1.5657 Seconds
```
Notes: Remediation/ — IRemediationExecutor + RemediationExecutor (all 11 §9 IDs), ProtectedProcesses guards enforced in executor (PID 4/self/parent/elevated). Reporting/PlainTextReportWriter. CoreServiceRegistration.AddFuPidCore. 6 guard/report tests + 1 live notepad kill integration test.

## T09 — WinUI shell
Status: DONE
Verify command: `dotnet build FU-PID.sln -c Debug -p:Platform=x64` then launch `FuPid.exe`, UI Automation navigate all four pages
Raw output:
```
  Determining projects to restore...
  All projects are up-to-date for restore.
  FuPid.Core -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.Core\bin\Debug\net10.0-windows\FuPid.Core.dll
  FuPid.Core.Tests -> E:\Workspaces\Xperimental\FU-PID\tests\FuPid.Core.Tests\bin\Debug\net10.0-windows\FuPid.Core.Tests.dll
E:\Workspaces\Xperimental\FU-PID\src\FuPid.App\Localization\StubLocalizer.cs(13,47): warning CS0067: The event 'StubLocalizer.PropertyChanged' is never used [E:\Workspaces\Xperimental\FU-PID\src\FuPid.App\FuPid.App.csproj]
  FuPid.App -> E:\Workspaces\Xperimental\FU-PID\src\FuPid.App\bin\x64\Debug\net10.0-windows10.0.19041.0\FuPid.dll

Build succeeded.

E:\Workspaces\Xperimental\FU-PID\src\FuPid.App\Localization\StubLocalizer.cs(13,47): warning CS0067: The event 'StubLocalizer.PropertyChanged' is never used [E:\Workspaces\Xperimental\FU-PID\src\FuPid.App\FuPid.App.csproj]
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
Notes: MainWindow — MicaBackdrop, custom title bar, elevation badge, NavigationView (Port Check \uE774, All Ports \uE71D, Range Scan \uE721, Settings). Views/: 4 placeholder pages. DI: AddFuPidCore + AddFuPidApp (StubLocalizer until T10). FlowDirection bind ready. Badge observed as non-admin (matches shell elevation state).

## T10 — Localization settings
Status: DONE
Verify command:
```powershell
dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Strings|FullyQualifiedName~Settings"
```
Raw output:
```
Passed!  - Failed: 0, Passed: 9, Skipped: 0, Total: 9, Duration: 62 ms
```
Notes: Binding-based `Localizer` + `Strings.cs` (153 keys × En/Fa, parity test green). `JsonSettingsStore` / `FavoritesStore` with atomic write + corrupt-file recovery; favorites seed includes Cosmos 8081. Language toggle on Settings page; `ShellViewModel` re-navigates Frame on language change (`EntranceNavigationTransitionInfo`). RTL evidence: `LocalizerSettingsTests.Persian_language_uses_right_to_left_flow_direction` asserts `FlowDirection.RightToLeft`; manual launch with `settings.json` `Language=1` (Persian) persisted `ConfirmBeforeKill=True` across restart. Nav/shell strings bind via `Loc[...]` (e.g. Persian nav: بررسی پورت، همه پورت‌ها، اسکن بازه، تنظیمات).

## T11 — Port check page
Status: DONE
Verify command:
```powershell
dotnet build FU-PID.sln -c Debug -p:Platform=x64
powershell -NoProfile -ExecutionPolicy Bypass -File .scratch/t11-verify.ps1
```
Raw output (excerpt — full log: `.scratch/t11-verify-output.txt`):
```
BUILD_EXIT_CODE=0
APP_ALIVE_4S=True
dotnet test --filter Category!=Integration => Passed 100/100

# Criterion 1 — non-administered exclusion port 1077 (netsh range 1077-1176, no *)
CRITERION_1_VERDICT=BlockedByExclusion PROCESSES=0
PROBE=AccessDenied/10013 EXCL administered=False
REMEDY=RESTART_WINNAT,RESERVE_PORT_PERSISTENT (+ COPY_COMMANDS in UI)

# Criterion 2 — administered range 50000-50059 (*)
SKIPPED: ports 50000-50059 bind successfully (Verdict Free); no BlockedByExclusion on this machine.
Closest differential: criterion 1 (non-administered exclusion blocks with DELETE_EXCLUSION absent).

# Criterion 3 — free port 47000 (not in netstat/exclusions)
CRITERION_3_VERDICT=Free PROBE=Success/0 all endpoints

# Criterion 4 — TCP 135
CRITERION_4_VERDICT=OccupiedByProcess PROC=1952 svchost PROBE=10048/10013 (no crash)

# Criterion 5 — registry ReservedPorts 1433-1434
CRITERION_5_REGISTRY_RESERVED=True (evidence panel flag set for port 1433)

# Criterion 6 — socket table vs netstat (All Ports page=T12; compared providers)
port 135: socket table PID 1952 == netstat LISTENING 1952

# Criterion 7 — scratch listener kill + re-check
C7_LISTENER=OccupiedByProcess PID=48680 powershell
C7_KILL_OK=True C7_AFTER=Free

# Criterion 8 — elevation metadata (standard user session)
NOT_ELEVATED warning present on port 135; elevated A/B not run in this session.

# Criterion 9 — PID 4 protected
CRITERION_9_HARD_BLOCKED=True CRITERION_9_EXECUTOR_REFUSED=True

# Criterion 10 — UAC decline
ShellViewModel shows Dialog.UacCancelled when TryRelaunchElevated returns false (1223 handled T03).

# Criterion 11 — abnormal dynamic range
netsh: Start Port 1024, Number of Ports 13977
WARN TCP_DYNAMIC_RANGE_ABNORMAL FIX=FIX_DYNAMIC_PORT_RANGE (reboot required in description)

# Criterion 15 — secret masking
CRITERION_15_MASKED=--conn "Server=x;Password=***;" (hunter2 absent)
```
Notes: PortCheckPage + ViewModels + DialogService + converters wired to IPortDiagnosticEngine/IRemediationExecutor. Core DI registers all providers. Health warning bars + 7 evidence expanders + remediation/copy-report.

## T12 — Remaining pages
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:
