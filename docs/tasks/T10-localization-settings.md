# T10 — Localization settings

## Goal

`Localizer`, both `Strings` tables (~120 keys × 2), `JsonSettingsStore`, `FavoritesStore`.

## Spec sections to read

§11, §12, §14.6

## Files to create

- `src/FuPid.App/Localization/Localizer.cs`
- `src/FuPid.App/Localization/Strings.en.resx` + `Strings.fa.resx`
- `src/FuPid.App/Settings/JsonSettingsStore.cs`
- `src/FuPid.App/Settings/FavoritesStore.cs`
- Key-parity test

## Verify command

```powershell
dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "FullyQualifiedName~Strings|FullyQualifiedName~Settings"
# then toggle language in running app
```

## Passes when

Key-parity test passes; paste key count; confirm shell flipped to RTL Persian and back, settings survived restart.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
