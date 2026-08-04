# T06 — Process inspectors

## Goal

`ProcessInspector`, `ServiceInspector`, `ProtectedProcesses`, secret masking.

## Spec sections to read

§4, §7.3, §7.4, §8, §13

## Files to create

- `src/FoPid.Core/Providers/IProcessInspector.cs` / `ProcessInspector.cs` (secret masking per §13)
- `src/FoPid.Core/Providers/IServiceInspector.cs` / `ServiceInspector.cs`
- `src/FoPid.Core/Remediation/ProtectedProcesses.cs`
- Tests under `tests/FoPid.Core.Tests/`

## Verify command

```powershell
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Process|FullyQualifiedName~Service|FullyQualifiedName~Safety|FullyQualifiedName~Mask"
```

## Passes when

All pass. Must resolve test process's own path, command line, elevation state; masking test asserts `hunter2` is absent.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
