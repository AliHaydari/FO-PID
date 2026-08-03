# T00 — Spike + harness

## Goal

WinUI-on-.NET-10 spike, then create `docs/PLAN.md`, `docs/STATE.md`, and all 13 `docs/tasks/*.md`.

## Spec sections to read

§2, §3, §14.2, §14.3, §14.4, §17

## Files to create

- `docs/PLAN.md` (verbatim copy of spec)
- `docs/STATE.md` (from §17.3 template)
- `docs/tasks/T00-spike.md` … `docs/tasks/T12-remaining-pages.md` (13 pointer files)

## Verify command

```powershell
dotnet build spike\FuPid.Spike\FuPid.Spike.csproj -c Debug
# then launch FuPid.Spike.exe, wait 5 s, confirm process alive, kill
```

## Passes when

Build exit code 0 **and** the process survived 5 s. Record which fallback rung of §14.4 was needed.

## Stop rule

If spike fails after all six rungs of §14.4, set status to `BLOCKED` and report to user (§17.5.2).
