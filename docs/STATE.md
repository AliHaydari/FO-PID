# FU-PID — Implementation State

Plan: docs/PLAN.md   |   Tasks: docs/tasks/

| ID  | Work order            | Status  | Verified at |
|-----|-----------------------|---------|-------------|
| T00 | Spike + harness       | DONE    | 2026-08-03  |
| T01 | Solution scaffold     | PENDING |             |
| T02 | Model                 | PENDING |             |
| T03 | Platform              | PENDING |             |
| T04 | Parsers               | PENDING |             |
| T05 | Native sockets        | PENDING |             |
| T06 | Process inspectors    | PENDING |             |
| T07 | Diagnostics           | PENDING |             |
| T08 | Remediation           | PENDING |             |
| T09 | WinUI shell           | PENDING |             |
| T10 | Localization settings | PENDING |             |
| T11 | Port check page       | PENDING |             |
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
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T02 — Model
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T03 — Platform
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T04 — Parsers
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T05 — Native sockets
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T06 — Process inspectors
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T07 — Diagnostics
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T08 — Remediation
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T09 — WinUI shell
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T10 — Localization settings
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T11 — Port check page
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:

## T12 — Remaining pages
Status: PENDING
Verify command:
Raw output:
```
(paste here)
```
Notes:
