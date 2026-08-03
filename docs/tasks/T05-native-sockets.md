# T05 — Native sockets

## Goal

`Native/` P/Invoke + `SocketTableProvider` + `SocketProbe`.

## Spec sections to read

§7.1, §7.2, §14.6

## Files to create

- `src/FuPid.Core/Native/` (P/Invoke, socket table, probe)
- Tests for `DecodePort` round-trip and excluded-port probe

## Verify command

```powershell
dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Native|FullyQualifiedName~Socket"
```

## Passes when

All pass, including `DecodePort` round-trip table **and** assertion that a naive no-byte-swap implementation would fail.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
