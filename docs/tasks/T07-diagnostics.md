# T07 — Diagnostics

## Goal

`PortDiagnosticEngine`, `RemediationPlanner`, `SystemHealthChecker` + fakes.

## Spec sections to read

§6, §9, §14.6

## Files to create

- `src/FoPid.Core/Diagnostics/PortDiagnosticEngine.cs`
- `src/FoPid.Core/Diagnostics/RemediationPlanner.cs`
- `src/FoPid.Core/Diagnostics/SystemHealthChecker.cs`
- Decision-table tests with fakes

## Verify command

```powershell
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Diagnostics"
```

## Passes when

≥ 14 tests: one per §6.2 decision row (8), the 3 nuances, and the 3 planner rules.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
