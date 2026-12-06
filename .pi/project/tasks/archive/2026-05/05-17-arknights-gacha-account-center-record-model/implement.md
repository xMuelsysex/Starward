# Implement Plan: Arknights Account Center Record Model

## Preconditions

- Stay in planning until user approves implementation.
- Before coding, load `trellis-before-dev` for current repository/package conventions.
- This task includes a database migration that drops test-stage Arknights tables; confirm again immediately before implementing the `DROP TABLE` migration.

## High-risk operation reminder

Database migration will delete:

- `ArknightsGachaItem`
- `ArknightsGachaCategory`

It must preserve:

- `ArknightsGachaInfo`

No migration of old test data is required.

## Implementation checklist

1. Database schema
   - Add next `DatabaseService` SQL migration.
   - Drop only `ArknightsGachaItem` and `ArknightsGachaCategory`.
   - Create `ArknightsGachaRecord` with official/request-context fields only.
   - Create unique constraint/index for `Uid + Position + GachaTs + CharName`.
   - Create `ArknightsGachaPool` with minimal pool metadata fields.
   - Add indexes for common reads: UID/time cursor, char name, pool matching metadata as needed.

2. Core models
   - Add `ArknightsGachaRecord` model that does not inherit `GachaLogItem` if possible.
   - Add `ArknightsGachaPool` model for cached metadata.
   - Add JSON DTOs for `gacha_table.json` minimal fields if not already covered by context.
   - Update `GachaLogJsonContext` source-generation entries.

3. Pool metadata cache
   - Add `gacha_table.json` URL constant.
   - Fetch and cache minimal `gachaPoolClient` data.
   - Use KVT timestamp `arknights_gacha_pool_updated_at` or equivalent.
   - Refresh if empty or older than about 7 days.
   - On failure, use existing cache; do not block record display if classification can fall back.

4. Classifier/projection service
   - Implement deterministic `GachaPoolId` match:
     - exact pool name
     - `GachaTs / 1000`
     - closed time range
     - exactly one candidate
   - Implement dynamic `GachaType` classifier with confirmed 0/1/2/3/4 rules.
   - Derive `RankType` and `Time` at query/export time.
   - Keep unknown `GachaType=0` visible/exportable but excluded from pity stats.

5. Sync path
   - Update Account Center sync to write `ArknightsGachaRecord` only.
   - Save `CategoryId/CategoryName` from current category context.
   - Save official history fields directly.
   - Use merge/upsert behavior: fill empty fields, do not overwrite non-empty with empty, report conflicts.
   - Do not write old tables.

6. Query/stat UI projection
   - Update `GetGachaLogItemEx` or add Arknights-specific projection from `ArknightsGachaRecord`.
   - Preserve ordering: `GachaTs ASC, Position ASC, CharName ASC`.
   - Preserve avatar projection from `ArknightsGachaInfo`.
   - Update stats to use dynamic `GachaType` and skip unknown type for pity cards.

7. Import
   - Support official/new/legacy-ish field names as fallbacks:
     - `name -> charName`
     - `rank_type -> rarity = rank_type - 1`
     - `time -> gachaTs` with UTC+8 for timezone-less strings
     - `position -> pos`
   - Require UID, charName, rarity, gachaTs, pos.
   - Allow user-confirmed current UID when JSON has no UID.
   - Skip missing/invalid records and report reasons.
   - Use conservative merge/upsert.

8. Export
   - Add user mode choice: official vs derived.
   - Official mode exports only official/request-context fields and metadata.
   - Derived mode appends dynamic fields and metadata.
   - Excel export should mirror the selected mode.

9. Tests/manual validation
   - Build `src/Starward/Starward.csproj` for win-x64 or existing project standard.
   - Static review token safety: no token/cookie persistence/log/export.
   - Manual test: sync real account, import official-like JSON, import legacy fallback JSON, export both modes, verify stats and unknown records.
   - Verify old test tables are dropped and `ArknightsGachaInfo` remains.

10. Spec/documentation
   - Update `.pi/project/spec/backend/arknights-gacha-account-center.md` after implementation.
   - Add/update manual test doc for this task.

## Validation commands

Suggested build command:

```powershell
dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64
```

If repository convention prefers runtime output path, use the closest known successful command from previous Arknights tasks.

## Rollback considerations

- Database migration dropping old tables is not reversible from inside the app.
- Since old data is test-stage and intentionally not migrated, users must re-sync/re-import.
- Keep implementation small and avoid touching HoYo gacha table behavior.
