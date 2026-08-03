# T09 — WinUI shell

## Goal

WinUI shell: `App`, `MainWindow`, DI, `NavigationView`, 4 empty pages, Mica, elevation badge.

## Spec sections to read

§10.1, §14.2, §14.3

## Files to create

- `src/FuPid.App/App.xaml` + code-behind
- `src/FuPid.App/MainWindow.xaml` + code-behind
- `src/FuPid.App/Views/` (4 empty pages)
- `src/FuPid.App/app.manifest` (§14.3)
- DI wiring

## Verify command

```powershell
dotnet build FU-PID.sln -c Debug
# then launch and navigate to all four pages
```

## Passes when

Build exit 0; paste observed badge text (`Administrator` or `Standard user…`) and confirm all four pages rendered.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
