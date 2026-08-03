# T04 — Parsers

## Goal

All 5 pure parsers + `Fixtures/RawOutput.cs` (Fixtures A–F verbatim from §1.3) + all parser tests.

## Spec sections to read

§1.3, §7.5–§7.10, §14.6

## Files to create

- `src/FuPid.Core/Parsing/` (all parsers)
- `tests/FuPid.Core.Tests/Fixtures/RawOutput.cs`
- Parser tests per §14.6

## Verify command

```powershell
dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Parsing"
```

## Passes when

≥ 20 tests, all pass. Must include the 22-range assertion, empty-portproxy assertion, and localized-header assertion.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
