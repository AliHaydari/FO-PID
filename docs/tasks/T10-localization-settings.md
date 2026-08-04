# T10 — Localization settings

## Goal

Binding-based `Localizer`, both `Strings` tables (~120 keys × 2), `JsonSettingsStore`, `FavoritesStore`.

## Spec sections to read

§11, §12, §14.6

## Files to create

- `src/FoPid.App/Localization/AppLanguage.cs`
- `src/FoPid.App/Localization/ILocalizer.cs` / `Localizer.cs` (binding-based indexer, §11 — not `.resw`/`.resx`)
- `src/FoPid.App/Localization/Strings.cs` (two `Dictionary<string,string>` tables: `En`, `Fa`)
- `src/FoPid.App/Services/ISettingsStore.cs` / `JsonSettingsStore.cs`
- `src/FoPid.App/Services/IFavoritesStore.cs` / `FavoritesStore.cs`
- Key-parity test

## Verify command

```powershell
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "FullyQualifiedName~Strings|FullyQualifiedName~Settings"
# then toggle language in running app
```

## Passes when

Key-parity test passes; paste key count; confirm shell flipped to RTL Persian and back, settings survived restart.

## Stop rule

If verify fails twice, set status to `BLOCKED` and report (§17.5.1).
