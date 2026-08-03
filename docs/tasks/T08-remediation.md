# T08 — Remediation

## Goal

`RemediationExecutor` (all 11 actions) + `PlainTextReportWriter`.

## Spec sections to read

§8, §9

## Files to create

- `src/FuPid.Core/Remediation/RemediationExecutor.cs`
- `src/FuPid.Core/Reporting/PlainTextReportWriter.cs`
- Guard tests + manual kill test instructions

## Verify command

```powershell
dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Remediation|FullyQualifiedName~Report"
# then manual notepad.exe kill test
```

## Passes when

Tests pass **and** manual test shows a `notepad.exe` listener killed with re-check flipping to `Free`. Paste both.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
