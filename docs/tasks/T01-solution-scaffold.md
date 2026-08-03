# T01 — Solution scaffold

## Goal

Solution + 3 projects + `Directory.Build.props` + `.gitignore`, all packages at pinned versions.

## Spec sections to read

§3, §4, §14.2

## Files to create

- `FU-PID.sln`
- `Directory.Build.props`
- `.gitignore`
- `src/FuPid.Core/FuPid.Core.csproj`
- `src/FuPid.App/FuPid.App.csproj` (use §14.2 exactly)
- `tests/FuPid.Core.Tests/FuPid.Core.Tests.csproj`

## Verify command

```powershell
dotnet build FU-PID.sln -c Debug
```

## Passes when

Exit 0, zero errors, and the build log names all three projects.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
