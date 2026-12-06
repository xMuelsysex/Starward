# Design: 小黑盒明日方舟寻访记录规范化导入

## Status

Planning. This design records decisions confirmed through the grill-me interview. Do not start implementation until the user reviews `prd.md`, `design.md`, and `implement.md`.

## Goals

- Add an Arknights-only JSON import source chooser after file selection.
- Normalize Xiaoheihe timestamp-grouped Arknights gacha exports into `ArknightsGachaRecord`.
- Keep Starward / official JSON import strict and source-scoped.
- Prevent duplicate rows when second-level imported records meet official millisecond records.
- Infer missing category fields from cached `ArknightsGameResource` gacha pool metadata where deterministic.
- Prevent local portable build output from retaining runtime user data.

## Non-goals

- Do not add database fields or change the existing `ArknightsGachaRecord` unique constraint.
- Do not persist import source/category source metadata.
- Do not add Xiaoheihe DTOs or JSON source-generation entries.
- Do not auto-export converted Starward JSON after Xiaoheihe import.
- Do not add an import preview/details window in the first version.
- Do not perform full-database duplicate cleanup; only repair records touched by the current import/sync batch.
- Do not modify `publish.cs` / the newer CI publishing pipeline in this task.
- Do not commit `xunfang_Data/` or current local sample data.

## Existing code boundaries

### UI entry

`GachaLogPage.ImportGachaLogAsync()` already has an Arknights-specific branch:

```text
if (_gachaLogService is ArknightsGachaService arknightsGachaService)
```

The import source selection belongs inside this branch so other games keep their current import flow.

### Service entry

`ArknightsGachaService` currently owns sync, import, export, cached pool metadata, projections, and SQLite writes. The new parsing/normalization logic should be split to a partial file:

```text
src/Starward/Features/Gacha/ArknightsGachaService.Import.cs
```

Keep generic insert/merge/SQLite write logic in `ArknightsGachaService.cs` for the first version because it is shared by Account Center sync and JSON import.

### Persistence

Existing table stays unchanged:

```sql
UNIQUE (Uid, Position, GachaTs, CharName)
```

Service-level cross-source identity additionally uses `Rarity`, but the database unique key does not change.

## Source selection UX

### Flow

```text
Click import JSON
→ pick .json file
→ if current service is ArknightsGachaService, lightly detect root structure
→ show Chinese hard-coded source dialog
→ user chooses Starward / 官方格式 or 小黑盒格式
→ if file lacks UID, use existing current UID confirmation flow
→ parse, normalize, merge, and toast summary
```

Cancellation behavior:

- File picker cancel: no-op.
- Source selection cancel: no-op.
- Missing-UID confirmation cancel: no-op.
- Missing-UID with no selected UID: warning toast, then no-op.

### Source hint detection

Detection is lightweight and root-only:

- `root.list` is array => recommend `Starward / 官方格式`.
- `root.data` is object => recommend `小黑盒格式`.
- root/root+`info` contains timestamp-like object properties => recommend `小黑盒格式`.
- Unknown => default to `Starward / 官方格式`.

Detection must not:

- fully parse records;
- refresh `gacha_table.json`;
- validate UID conflicts;
- validate every required field.

### Final validation

The user choice is final:

- No automatic fallback to another source.
- Mismatched structure is a file-level error.
- `export_app` is auxiliary:
  - missing => allowed;
  - current known source => allowed;
  - unknown tool name => allowed when structure matches;
  - explicitly another known source => file-level error.

Known source names should be centralized as helper checks, not scattered strings.

## Starward / 官方格式 parsing

### Structure

Required:

```json
{
  "info": { ... },
  "list": [ ... ]
}
```

Rules:

- Root must be object.
- `list` must be array.
- Root array is no longer accepted for Arknights official import.
- If both `list` and Xiaoheihe `data` are present, reject as mixed structure.
- Empty `list` is a legal empty import: toast no records, return `0`, do not switch UID.

### UID resolution

Use one UID for the whole file:

1. If `info.uid` is valid, every non-empty record UID must match it; fill missing record UIDs with `info.uid`.
2. If `info.uid` is missing and exactly one non-empty UID appears in `list`, use it for all missing record UIDs.
3. If no UID exists anywhere, request current UID confirmation.
4. If multiple UIDs or `info.uid` conflicts with record UID, reject the whole file.

A file UID different from the current selected UID is allowed and follows current Starward switching/adding behavior after import.

### Field parsing

Required per imported record after UID normalization:

- `uid` / `Uid`
- `charName` / `CharName`
- `rarity` / `Rarity`
- `gachaTs` / `GachaTs`
- `pos` / `position` / `Position`

No longer use these fallbacks for official format:

- `name` -> `charName`
- `rank_type` -> `rarity - 1`
- `time` -> `gachaTs`

`rarity`:

- JSON integer number or integer string only.
- Valid range `0..5`.

`gachaTs`:

- Unix milliseconds in range `[2000-01-01, 2100-01-01]` => preserve, official millisecond precision.
- Unix seconds in range `[2000-01-01, 2100-01-01]` => convert to `seconds * 1000`, second-level fallback precision.
- Other values => record-level skip.

`isNew`:

- Accept bool, `0/1`, `"0"/"1"`, `"true"/"false"`.
- Invalid values => `null`, warning, record still imported.

`Lang`:

- record `lang` first;
- `info.lang` second;
- missing => null.

## Xiaoheihe parsing

### Supported shapes

```json
{ "info": { ... }, "data": { "<unix_seconds>": { "p": "<pool>", "c": [...] } } }
```

```json
{ "<unix_seconds>": { "p": "<pool>", "c": [...] } }
```

```json
{ "info": { ... }, "<unix_seconds>": { "p": "<pool>", "c": [...] } }
```

Rules:

- Xiaoheihe source never accepts `list`.
- It does not support aliases such as `records` or `gacha`.
- If `data` exists, it must be an object and only `data` is read.
- If `data` exists and root-level timestamp groups also exist, reject as mixed Xiaoheihe structure.
- If `data` is absent, read root-level timestamp groups and ignore `info` as metadata.
- Empty `data`, no valid timestamp groups, or no valid records is a legal empty import: toast no records, return `0`.

### Group parsing

Timestamp key:

- Must be a positive integer Unix seconds value in a reasonable range (`2000-01-01` to `2100-01-01`).
- Millisecond keys are not accepted and are not divided by 1000.
- Invalid group timestamp => group-level skip and warning.

Group object:

- `p` is required and must be a non-empty string; maps to `PoolName`.
- `c` is required and must be array.
- Missing/empty `p`, missing `c`, or non-array `c` => group-level skip and warning.
- `c.length == 0` => group-level skip.
- `c.length > 10` => parse entries but warning for abnormal length.

Entry array:

- `[0]` charName: required non-empty string.
- `[1]` rarity: required integer number or integer string, range `0..5`, saved as-is, no `-1` conversion.
- `[2]` isNew: optional strict bool/0/1 parser. Invalid/missing => `null` + warning, not skip.
- Position is the entry index in `c`.
- GachaTs is `timestampSeconds * 1000` and has second-level fallback precision.

UID:

- `info.uid` may be number or string positive integer.
- Invalid/missing UID follows current UID confirmation flow.
- Xiaoheihe entries do not carry per-entry UID.

Lang:

- `info.lang` when present.
- default `zh-cn` when missing.
- International server handling is out of scope.

## Import result model

Use internal helper types in the import partial. Suggested concepts:

```text
ArknightsGachaRecordSource
- Official
- Xiaoheihe

ArknightsGachaTimestampPrecision
- SecondsFallback
- MillisecondsOfficial

ArknightsGachaImportSummary
- Source
- Uid
- ParsedRecords
- NormalizedRecords
- InsertedOrAffected
- FileDuplicateCount
- SkippedRecords
- SkippedGroups
- ConflictCount
- WarningReasons
- CategoryInferredCount
- CategoryMismatchWarningCount
- TimestampUpgradeCount
- CategoryOverrideCount
```

Exact type names may change during implementation; keep them internal and non-persistent.

## File-internal deduplication

Before database writes, deduplicate normalized records in memory.

Identity:

- Official import: use the cross-source identity after timestamp normalization (`Uid`, Unix second, `Position`, `CharName`, `Rarity`) so second/millisecond duplicates within one file can be reconciled.
- Xiaoheihe import: same identity.

Within a duplicate group:

- Prefer a record with millisecond precision over seconds fallback for `GachaTs`.
- Fill empty optional fields from non-empty values in later duplicates.
- Non-empty conflicts keep the first chosen value and add warning/conflict count.
- Duplicate records do not reject the whole file.

## Category inference

### Applicability

All Arknights JSON imports may infer missing category fields:

- Starward / 官方格式
- Xiaoheihe

Try inference only when a record is missing `CategoryId` or `CategoryName` and has `PoolName + GachaTs`.

### Pool cache

- Use existing `ArknightsGachaPool` cache backed by `ArknightsGameResource/gamedata/excel/gacha_table.json`.
- If inference is needed, call the existing best-effort refresh path (`TryRefreshGachaPoolsIfNeeded` or equivalent).
- Refresh failure must not block import.

### Match rule

A match is valid only when exactly one pool satisfies:

```text
record.PoolName == pool.GachaPoolName
pool.OpenTime <= record.GachaTs / 1000 <= pool.EndTime
```

If zero or multiple candidates match, leave missing category fields empty.

### Mapping

- Standard: `NORM`, `SINGLE`, `DOUBLE`, or rule `0/5/9` => `normal` / `标准寻访`.
- Classic/kernel: `CLASSIC`, `FESCLASSIC`, `CLASSIC_DOUBLE`, `CLASSIC_ATTAIN`, or rule `4/6/7/10` => `classic` / `中坚寻访`.
- Limited: `LIMITED`, or rule `1` => infer by pool `openTime` month in UTC+8:
  - Jan/Feb => `spring_fest` / `限定寻访\n春节`.
  - Jul/Aug/Sep => `summer_fest` / `限定寻访\n夏季`.
  - Other => `anniver_fest` / `限定寻访\n庆典`.
- Special: `LINKAGE`, `SPECIAL`, `ATTAIN`, `RETURN`, or rule `2/3/8/11` => `special` / `特殊寻访`.

Inference only fills missing fields:

- both missing => fill both;
- only id missing => fill id only;
- only name missing => fill name only;
- both present => do not overwrite.

If imported `CategoryId` and `CategoryName` look inconsistent, warn only; do not reject, skip, or correct with inference.

## Merge and timestamp precision

### Cross-source identity

Cross-source identity is:

```text
Uid + UnixSecond + Position + CharName + Rarity
```

`Rarity` mismatch means not the same cross-source record and does not participate in second/millisecond merge.

### Timestamp precision

- Seconds fallback rows have `GachaTs = seconds * 1000`.
- Official millisecond rows have a millisecond `GachaTs` value and source `Official` with millisecond precision.
- Official format rows whose `gachaTs` was 10-digit seconds are still source `Official`, but time precision is seconds fallback and cannot upgrade other records.

### Incoming seconds fallback

When importing seconds fallback records:

1. Find existing rows with the same cross-source identity in the same second.
2. If an existing millisecond row exists, rewrite incoming `GachaTs` to the existing millisecond value and merge into it.
3. If only a seconds row exists, merge normally by unique key.

### Incoming official millisecond

When importing/syncing official millisecond records:

1. Find existing rows with the same cross-source identity in the same second.
2. If a seconds fallback row exists and no target millisecond row exists, update the seconds row `GachaTs` to incoming millisecond value, then merge fields.
3. If a target millisecond row already exists, merge the seconds row’s fillable fields into the millisecond row, then delete the seconds row.
4. Then merge incoming fields into the final target row.

This logic must run for:

- Account Center sync;
- Starward / 官方格式 JSON import with millisecond `gachaTs`.

Do not run a full-database duplicate cleanup. Only process identities touched by current incoming records.

## Merge field policy

General policy:

- New empty value never overwrites old non-empty value.
- Old empty value may be filled from new non-empty value.
- Non-empty conflict keeps old value and increments/report conflict.

`PoolName`:

- Not part of identity.
- Old empty + new non-empty => fill.
- Old non-empty + new empty => keep old.
- Both non-empty and different => keep old, report conflict.
- Official source does not automatically overwrite old `PoolName`.

`CategoryId` / `CategoryName`:

- Xiaoheihe-provided categories are inference fills and do not have official priority.
- Starward / 官方格式 explicit category fields are official-format fields, regardless of `export_app`.
- Official source may overwrite old category only when the old value equals what current inference would produce from old record `PoolName + GachaTs + gacha_table.json`.
- Otherwise category conflicts keep old values and are reported.

`IsNew`:

- Null may be filled by non-null.
- Non-null conflict keeps old and reports.

`Lang`:

- Empty/null may be filled.
- Non-empty conflict keeps old and reports.

## UI toast summary

Use existing toast style, no new window.

Include only non-zero / useful counts, such as:

- source;
- parsed/imported count;
- inserted/merged count where available;
- skipped record/group counts;
- file duplicates merged;
- conflicts kept old;
- inferred category count;
- category warnings/overrides;
- official timestamp upgrades;
- warning reason summary.

Empty import should toast “没有可导入记录” (or equivalent local style) and return `0`.

## Build output privacy design

### Current issue

Local portable output directories under repository `build/` may be run as portable Starward instances and then accumulate runtime data:

```text
build/Starward/StarwardDatabase.db
build/Starward/config.ini
build/Starward/.cache/
build/Starward/DatabaseBackup/
build/Starward/Screenshots/
```

Because `build.ps1` reuses `$Output`, old runtime files can remain in future build artifacts.

### Desired behavior

Before local build, `build.ps1` should remove only known runtime/privacy data under repository `build/` output roots:

- `config.ini`
- `StarwardDatabase.db`
- `StarwardDatabase.db-wal`
- `StarwardDatabase.db-shm`
- `.cache`
- `DatabaseBackup`
- `Screenshots`

Safety boundaries:

- Do not delete the whole `$Output` directory.
- Do not clean paths outside repository `build/`.
- For `-Output` outside `build/`, print warning and skip cleanup.
- Do not modify `publish.cs` in this task.

## Verification strategy

First version uses build + manual validation rather than a new test project.

Manual cases must cover:

- Starward official JSON.
- Xiaoheihe `info + data`.
- Xiaoheihe bare timestamp root.
- Xiaoheihe `info + root timestamp`.
- Missing UID confirmation.
- UID conflict rejection.
- Mixed `list + data` rejection.
- File-internal duplicates.
- Xiaoheihe/seconds first, official milliseconds later => no duplicate and timestamp upgrade.
- Category inference and category warning behavior.
- `build.ps1` PowerShell parse, `git diff --check`, and static review of cleanup path guard.

## Spec update

After implementation and validation, update the durable Trellis spec(s), especially:

- `.pi/project/spec/backend/arknights-gacha-account-center.md`

Record the implemented import source chooser, Xiaoheihe shapes, second/millisecond merge contract, category inference, and privacy cleanup rules where appropriate.
