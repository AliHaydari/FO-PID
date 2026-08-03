# T02 — Model

## Goal

Every `Model/` record and enum.

## Spec sections to read

§5

## Files to create

All types under `src/FuPid.Core/Model/` per §5 (records, enums, verdict types).

## Verify command

```powershell
dotnet build FU-PID.sln -c Debug
```

## Passes when

Exit 0.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
