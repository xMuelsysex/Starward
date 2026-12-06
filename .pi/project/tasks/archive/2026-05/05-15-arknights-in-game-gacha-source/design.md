# Design: Arknights gacha records aligned to Hypergryph Account Center

## Status

Planning. This document records product and data-model decisions confirmed in the design interview.

## Goals

- Make Arknights gacha records follow Hypergryph Account Center semantics instead of forcing them into the HoYo `GachaLogItem` source-of-truth shape.
- Remove meaningless hashed `gacha_type` values from Arknights persisted data.
- Keep Starward UI/stat/export support by deriving view fields from official records plus local metadata at query/export time.
- Use `ArknightsGameResource` as an external metadata cache for pool matching, not as the source-of-truth record store.

## Confirmed source data

### Account Center category endpoint

`GET /user/api/inquiry/gacha/cate?uid={uid}` returns category objects with at least:

- `id` — saved as `CategoryId` in Starward planning terminology.
- `name` — saved as `CategoryName` in Starward planning terminology.

`CategoryId` is not an official field name; it maps the official category object `id` and the `category` query parameter used by the history endpoint.

### Account Center history endpoint

`GET /user/api/inquiry/gacha/history?uid={uid}&category={category}&size={size}&pos={pos?}&gachaTs={gachaTs?}` returns records with at least:

- `poolName`
- `charName`
- `rarity`
- `isNew`
- `pos`
- `gachaTs`

There is no official per-record `id` and no direct `gachaPoolId` in the history item.

## New source-of-truth table

Create a new `ArknightsGachaRecord` table as the only source of truth for Arknights gacha records.

It stores only Hypergryph Account Center official fields and official request context:

- `Uid`
- `CategoryId` — nullable for imports that only contain history records; do not persist an `unknown` placeholder.
- `CategoryName` — nullable for imports that only contain history records; do not persist an `unknown` placeholder.
- `PoolName` — nullable for imports that omit pool names; UI may display an unknown-pool placeholder without persisting it.
- `CharName`
- `Rarity`
- `IsNew` — nullable; missing imported values remain unknown instead of defaulting to false.
- `Position` — official `pos`; required for the first implementation phase.
- `GachaTs`
- `Lang` — nullable; missing imported values remain null in the first phase.

Do **not** persist these derived or non-official fields in `ArknightsGachaRecord`:

- `Id`
- `GachaType`
- `GachaPoolId`
- `RankType`
- `Time`

These are derived at query/export time:

- `RankType = Rarity + 1`
- `Time = DateTimeOffset.FromUnixTimeMilliseconds(GachaTs)`
- `GachaType = classifier(CategoryName, PoolName, matched pool metadata)`
- `GachaPoolId = unique pool metadata match, else null`

## Record uniqueness

Because the official history record has no `id`, do not invent/persist one.

First implementation phase requires `pos`, so uniqueness is based on official fields:

- Confirmed unique identity / unique constraint: `Uid + Position + GachaTs + CharName`.
- `CategoryId` is stored when available, but JSON import does not require it because raw history exports may omit category context.
- Records without `pos` are out of scope for the first phase and should be skipped during import with a clear report.

## Old table handling

Existing test-stage tables are not public compatibility contracts.

Database migration should delete only:

- `ArknightsGachaItem`
- `ArknightsGachaCategory`

Do not migrate old data. Users can re-sync/re-import with the new structure.

Keep:

- `ArknightsGachaInfo` — operator/avatar metadata cache, unrelated to old record/category semantics.

## Pool metadata cache

Create/cache a separate `ArknightsGachaPool` metadata table from:

`https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/gamedata/excel/gacha_table.json`

First phase caches only minimal summary fields:

- `GachaPoolId`
- `GachaPoolName`
- `OpenTime`
- `EndTime`
- `GachaRuleType`
- `GuaranteeName`

Do not cache large unused fields in phase 1:

- `gachaPoolDetail`
- `dynMeta`
- colors
- linkage/limit params
- other unused rule payloads

Refresh policy:

- If cache is empty, fetch when needed.
- If last successful refresh is older than about 7 days, refresh opportunistically.
- On refresh failure, use existing cache.
- If no cache exists, classify with `CategoryName`/`PoolName` heuristics and keep uncertain records as unknown.

## GachaPoolId matching

Only return a `GachaPoolId` on deterministic match:

1. `PoolName == GachaPoolName` exactly.
2. `recordTimeSeconds = GachaTs / 1000`.
3. `OpenTime <= recordTimeSeconds <= EndTime`.
4. Exactly one candidate matches.

If zero or multiple candidates match, derived `GachaPoolId` is null.

## GachaType classifier

`GachaType` is derived, not persisted in `ArknightsGachaRecord`.

Confirmed classification values:

- `0` = unknown / unclassified headhunting.
- `1` = standard headhunting.
- `2` = limited headhunting.
- `3` = kernel/classic headhunting.
- `4` = special headhunting.

Initial classification rules:

- `1` standard:
  - `NORM`
  - `DOUBLE` / 标准选调
  - clear standard / 常驻标准 names.
- `2` limited:
  - `LIMITED`
  - clear limited names.
- `3` kernel/classic:
  - `CLASSIC`
  - `FESCLASSIC`
  - `CLASSIC_DOUBLE`
  - `CLASSIC_ATTAIN`
  - 中坚选调 / 中坚甄选.
- `4` special:
  - `LINKAGE`
  - `SPECIAL`
  - `ATTAIN`
  - `RETURN`
  - other clearly non-standard/non-limited/non-kernel event headhunting.

Classifier priority:

1. Matched pool metadata (`GachaPoolId` / `GachaRuleType` / prefix).
2. `CategoryName`.
3. `PoolName` keywords.
4. Unknown (`0`).

Unknown records are visible/exportable but do not participate in standard/limited/kernel/special pity statistics.

## Query ordering

Follow the old Arknights table/service behavior: records are read oldest-to-newest by cursor time, equivalent to the previous `ORDER BY GachaTs, Position, Id`.

Because the new source-of-truth table does not persist `Id`, use:

- `GachaTs ASC`
- `Position ASC`
- `CharName ASC` as a deterministic tie-breaker when needed.

UI layers may reverse the display order if a newest-first view is needed, but statistics/export source order should stay old-table-compatible.

## Merge/upsert contract

For an existing record with the same confirmed unique identity (`Uid + Position + GachaTs + CharName`), first phase merge is conservative:

- Fill old empty/null fields with new non-empty values.
- Never let new empty/null values overwrite old non-empty values.
- If old non-empty and new non-empty values conflict, keep the existing value and include the conflict in sync/import reporting.
- Do not add an `ImportSource` or other non-official source-tracking field in the first phase.

## Import contract

First phase import accepts only records that can determine:

- `Uid` — from `info.uid`, record `uid`, or user-confirmed current selected UID.
- `charName` — fallback from `name`.
- `rarity` — fallback from `rank_type - 1`; accepted range is `0..5` (`rank_type` fallback must be `1..6`).
- `gachaTs` — fallback from `time` converted to milliseconds; timezone-less time strings are interpreted as UTC+8 for `arknights_cn`, while offset-aware strings use their own offset.
- `pos` — fallback from `position`.

Records missing `pos` are skipped in phase 1; support for no-pos records is deferred.

Optional import fields:

- `poolName` / `pool_name`
- `isNew` / `is_new`
- `category_id` / `category` / `CategoryId`
- `category_name` / `CategoryName`
- `lang`

If JSON has no UID but a current Arknights UID is selected, import may proceed only after an explicit confirmation showing the target UID.

## Export contract

Let the user choose export mode.

### Official mode

Export only official/request-context fields:

- `uid`
- `category_id`
- `category_name`
- `poolName`
- `charName`
- `rarity`
- `isNew`
- `pos`
- `gachaTs`
- `lang`

Set metadata like:

- `export_mode = official`
- `contains_derived_fields = false`

### Derived mode

Export official fields plus Starward-derived fields:

- `gacha_type`
- `gacha_type_name`
- `gacha_pool_id`
- `rank_type`
- `time`

Set metadata like:

- `export_mode = derived`
- `contains_derived_fields = true`

Import may use derived/legacy fields as fallback, but source-of-truth persistence is still based on official fields.

## Security boundaries

- Do not persist or log `x-account-token`, `x-role-token`, Cookie, or raw request headers.
- Do not use game process injection, HTTPS MITM, certificate installation, or client file modification.
- Existing Account Center WebView remains the default sync route unless a safe local source is separately verified.
