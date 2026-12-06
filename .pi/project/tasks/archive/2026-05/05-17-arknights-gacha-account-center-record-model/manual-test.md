# Manual Test Plan: Arknights Account Center Record Model

Date: 2026-05-17

## Automated validation already run

```powershell
dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 -v:minimal
```

Result: build succeeded. Remaining warnings are pre-existing project-wide nullable/trim warnings; the final targeted scan reported no Arknights-specific warnings or errors.

## Static review checklist

- [x] `ArknightsGachaRecord` contains only official/request-context fields: `Uid`, `CategoryId`, `CategoryName`, `PoolName`, `CharName`, `Rarity`, `IsNew`, `Position`, `GachaTs`, `Lang`.
- [x] `ArknightsGachaRecord` does not persist `Id`, `GachaType`, `GachaPoolId`, `RankType`, or `Time`.
- [x] `Sql_v21` drops only `ArknightsGachaItem` and `ArknightsGachaCategory`.
- [x] `Sql_v21` preserves `ArknightsGachaInfo`.
- [x] `Sql_v21` creates `ArknightsGachaRecord` with `UNIQUE(Uid, Position, GachaTs, CharName)`.
- [x] `Sql_v21` creates minimal `ArknightsGachaPool` cache columns only.
- [x] No new writes to `ArknightsGachaItem` / `ArknightsGachaCategory` remain.
- [x] Token scan found no Arknights `x-account-token`, `x-role-token`, or cookie persistence/log/export paths; only UID is saved via `arknights_gacha_uid`.

## Manual database migration check

1. Start with a database at user version 20 containing:
   - `ArknightsGachaItem`
   - `ArknightsGachaCategory`
   - `ArknightsGachaInfo`
2. Launch Starward with the new build.
3. Verify SQLite schema:
   - `PRAGMA USER_VERSION` returns `21`.
   - `ArknightsGachaItem` is absent.
   - `ArknightsGachaCategory` is absent.
   - `ArknightsGachaInfo` still exists and keeps rows.
   - `ArknightsGachaRecord` exists with no `Id/GachaType/GachaPoolId/RankType/Time` columns.
   - `ArknightsGachaPool` exists with only minimal summary fields.

## Manual sync check

1. Open Arknights CN gacha page and choose Account Center WebView sync.
2. Confirm credentials are captured only from `ak.hypergryph.com` gacha inquiry requests.
3. Sync current records.
4. Verify rows are inserted into `ArknightsGachaRecord` only.
5. Verify each synced row has category context copied from the current category:
   - `CategoryId = category.id`
   - `CategoryName = category.name`
6. Repeat sync.
7. Verify duplicate rows are merged by `Uid + Position + GachaTs + CharName` and do not create duplicates.
8. Verify sync continues paging all categories and does not stop because rows already exist.

## Manual pool metadata / projection check

1. Clear `ArknightsGachaPool` and `KVT` key `arknights_gacha_pool_updated_at`.
2. Open Arknights gacha records.
3. Verify the app attempts to download `gacha_table.json`.
4. Simulate failed download with old cache present; records should still display using old cache.
5. Verify exact pool id derivation:
   - exact `PoolName == GachaPoolName`
   - `GachaTs / 1000` inside inclusive `[OpenTime, EndTime]`
   - exactly one candidate
6. Verify ambiguous or missing matches export/display with `gacha_pool_id = null` / empty Excel cell.
7. Verify unknown `GachaType = 0` records remain visible but are not included in standard/limited/kernel/special pity cards.

## Manual import check

Prepare three JSON files:

1. Official mode shape:
   - `uid`, `category_id`, `category_name`, `poolName`, `charName`, `rarity`, `isNew`, `pos`, `gachaTs`, `lang`.
2. Derived mode shape:
   - official fields plus `gacha_type`, `gacha_type_name`, `gacha_pool_id`, `rank_type`, `time`.
3. Legacy-ish fallback shape:
   - `name`, `rank_type`, `time`, `position`, optional `pool_name`, `is_new`.

Checks:

- [ ] Official file imports successfully.
- [ ] Derived file imports successfully; derived fields are ignored for persistence except fallback fields when official fields are missing.
- [ ] Legacy-ish file imports successfully when required fallback fields exist.
- [ ] Time strings without timezone are interpreted as UTC+8.
- [ ] Time strings with explicit offset or `Z` use their own offset.
- [ ] Records missing UID require user confirmation to import into current selected UID.
- [ ] Records missing any required field (`uid`, `charName/name`, `rarity/rank_type`, `gachaTs/time`, `pos/position`) are skipped and skip reasons are reported.
- [ ] Re-import with conflicting optional fields keeps existing non-empty values and reports conflicts.

## Manual export check

1. Export JSON in official mode.
   - Verify `info.export_mode = official`.
   - Verify `info.contains_derived_fields = false`.
   - Verify list rows contain only official/request-context fields.
   - Verify no `gacha_type`, `gacha_pool_id`, `rank_type`, or `time` fields are present.
2. Export JSON in derived mode.
   - Verify `info.export_mode = derived`.
   - Verify `info.contains_derived_fields = true`.
   - Verify rows include `gacha_type`, `gacha_type_name`, `gacha_pool_id`, `rank_type`, and `time`.
3. Export Excel in official mode.
   - Verify columns mirror official fields.
4. Export Excel in derived mode.
   - Verify columns include official fields plus derived columns.

## Manual statistics/UI check

1. Open a UID with standard, limited, kernel, special, and unknown records.
2. Verify all records display in the list.
3. Verify item avatars still come from `ArknightsGachaInfo` and missing icons leave rows readable.
4. Verify standard/limited/kernel/special statistics exclude unknown type `0` records.
5. Verify pool separator rows appear only in UI/stat lists and are not exported or counted as records.
6. Verify Arknights pity progress uses 99-pull scale and starts highlighting after 50 pulls.
