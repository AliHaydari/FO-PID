# T11 — Port check page

## Goal

`PortCheckPage` complete — input, favorites, verdict card, all 7 evidence expanders, all action buttons, dialogs, copy-report.

## Spec sections to read

§6, §9, §10.2, §10.6, §14.5

## Files to create

- `src/FoPid.App/Views/PortCheckPage.xaml` + ViewModel
- Dialogs per §10.6
- Copy-report integration

## Verify command

```powershell
dotnet run --project src\FoPid.App\FoPid.App.csproj
# execute acceptance criteria 1–11 and 15 from §14.5
```

## Passes when

Each criterion recorded individually with observed verdict text and raw command output compared against.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
