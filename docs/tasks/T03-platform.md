# T03 — Platform

## Goal

`Platform/` — `ProcessRunner`, `NetshRunner`, `ElevationContext`.

## Spec sections to read

§7.11, §7.12

## Files to create

- `src/FuPid.Core/Platform/ProcessRunner.cs`
- `src/FuPid.Core/Platform/NetshRunner.cs`
- `src/FuPid.Core/Platform/ElevationContext.cs`
- Integration tests under `tests/FuPid.Core.Tests/`

## Verify command

```powershell
dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Platform"
```

## Passes when

≥ 3 tests, all pass; one captures non-empty output from `netsh int ipv4 show dynamicport tcp`.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
