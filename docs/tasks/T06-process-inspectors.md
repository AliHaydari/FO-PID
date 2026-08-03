# T06 — Process inspectors

## Goal

`ProcessInspector`, `ServiceInspector`, `ProtectedProcesses`, secret masking.

## Spec sections to read

§7.3, §7.4, §8, §13

## Files to create

- `src/FuPid.Core/Inspection/ProcessInspector.cs`
- `src/FuPid.Core/Inspection/ServiceInspector.cs`
- `src/FuPid.Core/Safety/ProtectedProcesses.cs`
- Secret masking utility + tests

## Verify command

```powershell
dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Process|FullyQualifiedName~Service|FullyQualifiedName~Safety|FullyQualifiedName~Mask"
```

## Passes when

All pass. Must resolve test process's own path, command line, elevation state; masking test asserts `hunter2` is absent.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
