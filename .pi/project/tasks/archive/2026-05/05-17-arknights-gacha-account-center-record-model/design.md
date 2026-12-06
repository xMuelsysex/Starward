# Design: Arknights gacha records aligned to Hypergryph Account Center

## Status

Planning. Decisions are confirmed through the design interview.

## Goals

- Make Arknights gacha records follow Hypergryph Account Center semantics instead of forcing them into the HoYo `GachaLogItem` source-of-truth shape.
- Remove meaningless hashed `gacha_type` values from persisted Arknights data.
- Keep Starward UI/stat/export support by deriving view fields from official records plus local metadata at query/export time.
- Use `ArknightsGameResource` as an external metadata cache for pool matching, not as the source-of-truth record store.

## Source data

### Category endpoint

`GET /user/api/inquiry/gacha/cate?uid={uid}` returns category objects with at least:

- `id` — saved as `CategoryId` in Starward planning terminology.
- `name` — saved as `CategoryName`.

`CategoryId` is not an official field name; it maps the official category object `id` and the `category` query parameter used by the history endpoint.

### History endpoint

`GET /user/api/inquiry/gacha/history?uid={uid}&category={category}&size={size}&pos={pos?}&gachaTs={gachaTs?}` returns records with at least:

- `poolName`
- `charName`
- `rarity`
- `isNew`
- `pos`
- `gachaTs`

There is no official per-record `id` and no direct `gachaPoolId` in the history item.

## Tables

### `ArknightsGachaRecord`

Only stores official fields and official request context:

| Column | Required | Source |
| --- | --- | --- |
| `Uid` | Yes | role/info, request UID, import context |
| `CategoryId` | No | category `id` / request `category` |
| `CategoryName` | No | category `name` |
| `PoolName` | No | history `poolName` |
| `CharName` | Yes | history `charName` / import fallback `name` |
| `Rarity` | Yes | history `rarity` / import fallback `rank_type - 1` |
| `IsNew` | No | history `isNew` |
| `Position` | Yes in phase 1 | history `pos` / import fallback `position` |
| `GachaTs` | Yes | history `gachaTs` / import fallback `time` |
| `Lang` | No | import/export metadata when present |

Do not store:

- `Id`
- `GachaType`
- `GachaPoolId`
- `RankType`
- `Time`

Recommended DDL shape:

```sql
CREATE TABLE IF NOT EXISTS ArknightsGachaRecord
(
    Uid          INTEGER NOT NULL,
    CategoryId   TEXT,
    CategoryName TEXT,
    PoolName     TEXT,
    CharName     TEXT    NOT NULL,
    Rarity       INTEGER NOT NULL,
    IsNew        INTEGER,
    Position     INTEGER NOT NULL,
    GachaTs      INTEGER NOT NULL,
    Lang         TEXT,
    UNIQUE (Uid, Position, GachaTs, CharName)
);
```

### `ArknightsGachaPool`

Caches minimal `ArknightsGameResource` pool metadata from:

`https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/gamedata/excel/gacha_table.json`

Columns:

| Column | Source |
| --- | --- |
| `GachaPoolId` | `gachaPoolId` |
| `GachaPoolName` | `gachaPoolName` |
| `OpenTime` | `openTime` |
| `EndTime` | `endTime` |
| `GachaRuleType` | `gachaRuleType` |
| `GuaranteeName` | `guaranteeName` |

Do not cache large unused fields in phase 1 (`gachaPoolDetail`, `dynMeta`, colors, linkage/limit params, etc.).

Refresh policy:

- Fetch when cache is empty and needed.
- Refresh opportunistically when last successful refresh is older than about 7 days.
- On refresh failure, use existing cache.
- Without cache, classify only from `CategoryName`/`PoolName`; uncertain records stay unknown.

Use a KVT timestamp such as `arknights_gacha_pool_updated_at`.

### Old tables

Drop in database migration:

- `ArknightsGachaItem`
- `ArknightsGachaCategory`

Do not migrate old data. It was test-stage only.

Keep:

- `ArknightsGachaInfo` operator/avatar metadata cache.

## Derived projections

Derived at query/export time:

- `RankType = Rarity + 1`
- `Time = DateTimeOffset.FromUnixTimeMilliseconds(GachaTs)`
- `GachaPoolId = exact unique pool metadata match, otherwise null`
- `GachaType = classifier(CategoryName, PoolName, matched pool metadata)`

### GachaPoolId matching

Only return a `GachaPoolId` if all are true:

1. `PoolName == GachaPoolName` exactly.
2. `recordTimeSeconds = GachaTs / 1000`.
3. `OpenTime <= recordTimeSeconds <= EndTime`.
4. Exactly one candidate matches.

No fuzzy matching in phase 1.

### GachaType classifier

Values:

- `0` = unknown / unclassified headhunting.
- `1` = standard headhunting.
- `2` = limited headhunting.
- `3` = kernel/classic headhunting.
- `4` = special headhunting.

Rules:

- Standard: `NORM`, `DOUBLE` / 标准选调, clear standard / 常驻标准 names.
- Limited: `LIMITED`, clear limited names.
- Kernel/classic: `CLASSIC`, `FESCLASSIC`, `CLASSIC_DOUBLE`, `CLASSIC_ATTAIN`, 中坚选调 / 中坚甄选.
- Special: `LINKAGE`, `SPECIAL`, `ATTAIN`, `RETURN`, other clearly non-standard/non-limited/non-kernel event headhunting.

Priority:

1. Matched pool metadata (`GachaPoolId` / `GachaRuleType` / ID prefix).
2. `CategoryName`.
3. `PoolName` keywords.
4. Unknown (`0`).

Unknown records are visible/exportable but do not participate in pity statistics.

## Ordering

Follow old Arknights service behavior: oldest-to-newest, equivalent to prior `ORDER BY GachaTs, Position, Id`.

New ordering:

```sql
ORDER BY GachaTs ASC, Position ASC, CharName ASC
```

UI can reverse for display if needed; statistics/export source order should stay old-table-compatible.

## Merge/upsert

For an existing record with the same unique identity (`Uid + Position + GachaTs + CharName`):

- Fill old empty/null fields with new non-empty values.
- New empty/null values never overwrite old non-empty values.
- If old non-empty and new non-empty values conflict, keep existing value and report the conflict.
- Do not add `ImportSource` or other non-official source-tracking fields in phase 1.

## Import

First phase accepts records that can determine:

- `Uid`: from `info.uid`, record `uid`, or explicit user confirmation to import into current selected UID.
- `charName`: fallback from `name`.
- `rarity`: fallback from `rank_type - 1`; accepted `rarity` range `0..5`, accepted fallback `rank_type` range `1..6`.
- `gachaTs`: fallback from `time`; timezone-less strings are interpreted as UTC+8 for `arknights_cn`, offset-aware strings use their own offset.
- `pos`: fallback from `position`.

Records missing `pos` are skipped in phase 1.

Optional fields:

- `poolName` / `pool_name`
- `isNew` / `is_new`
- `category_id` / `category` / `CategoryId`
- `category_name` / `CategoryName`
- `lang`

## Export

User chooses export mode.

### Official mode

Fields:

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

Metadata:

- `export_mode = official`
- `contains_derived_fields = false`

### Derived mode

Official fields plus:

- `gacha_type`
- `gacha_type_name`
- `gacha_pool_id`
- `rank_type`
- `time`

Metadata:

- `export_mode = derived`
- `contains_derived_fields = true`

Import may use derived/legacy fields as fallback, but persistence remains based on official fields.

## Security

- Never persist or log `x-account-token`, `x-role-token`, Cookie, or raw request headers.
- Do not use game process injection, HTTPS MITM, certificate installation, or client file modification.
- Existing Account Center WebView remains the default sync route unless a safe local source is separately verified.
