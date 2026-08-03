# T12 — Remaining pages

## Goal

`AllPortsPage`, `RangeScanPage`, `SettingsPage`, `README.md`.

## Spec sections to read

§10.3, §10.4, §10.5, §14.5

## Files to create

- `src/FuPid.App/Pages/AllPortsPage.xaml`
- `src/FuPid.App/Pages/RangeScanPage.xaml`
- `src/FuPid.App/Pages/SettingsPage.xaml`
- `README.md` (screenshots, excluded-port explainer, netsh cheat-sheet)

## Verify command

```powershell
# acceptance criteria 12–14 from §14.5
dotnet build FU-PID.sln -c Release
```

## Passes when

All three criteria recorded; Release build exit 0.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
