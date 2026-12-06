# Implement Plan: 小黑盒明日方舟寻访记录规范化导入

## Preconditions

- Stay in planning until the user reviews and approves `prd.md`, `design.md`, and this plan.
- Do not run `task.py start` until review approval.
- Do not commit or push unless the user explicitly asks.
- Do not submit `xunfang_Data/` or `nul`.
- Build output privacy code has already been started in `build.ps1`; still validate it with the rest of this task.

## High-risk reminders

- Do not delete existing local `build/Starward*` data during planning. The approved action so far was “modify `build.ps1`, do not delete current files”.
- Any future command that deletes existing `build/Starward*/StarwardDatabase.db`, `config.ini`, `.cache`, backups, or screenshots needs separate explicit confirmation.
- Do not introduce a database migration. The DB unique constraint remains unchanged.
- Do not log or persist account tokens/cookies.

## Work plan

### 1. Re-check current code and nearby patterns

Read current implementation before editing:

- `src/Starward/Features/Gacha/GachaLogPage.xaml.cs`
- `src/Starward/Features/Gacha/ArknightsGachaService.cs`
- `src/Starward.Core/Gacha/Arknights/ArknightsGachaRecord.cs`
- `src/Starward.Core/Gacha/Arknights/ArknightsGachaPool.cs`
- `src/Starward/Features/Database/DatabaseService.cs` table definition for `ArknightsGachaRecord`
- `build.ps1`

Keep comments in the existing codebase language/style.

### 2. Add Arknights import source chooser UI

Modify only the Arknights branch in `GachaLogPage.ImportGachaLogAsync()`.

Add a dialog similar to existing `SelectArknightsExportModeAsync()`:

- title: `明日方舟导入来源`
- Chinese hard-coded description.
- `ComboBox` with:
  - `Starward / 官方格式`
  - `小黑盒格式`
- default selected index from lightweight source hint.
- cancel returns `null` and import method returns silently.

Suggested page-level helper/type:

```text
SelectArknightsImportSourceAsync(file)
ArknightsImportSourceItem
```

The UI helper can map to a service enum or a service-facing string. Prefer exposing a small internal/public enum from service if accessible; avoid scattered strings.

### 3. Create `ArknightsGachaService.Import.cs`

Use a partial class file in `src/Starward/Features/Gacha/`.

Move or replace existing import-specific helpers where practical:

- source hint detection;
- `ImportNeedsCurrentUid(file, source)`;
- `ImportGachaLog(file, currentUid, source)`;
- Starward official parser;
- Xiaoheihe parser;
- UID resolver;
- strict primitive parsers;
- file-internal dedup;
- category inference fill;
- import summary/toast composition.

Leave general SQLite write/merge helpers in `ArknightsGachaService.cs` for now.

### 4. Define internal control types

Add internal/private enum(s), no DB persistence:

```text
ArknightsGachaRecordSource
- Official
- Xiaoheihe

ArknightsGachaTimestampPrecision
- SecondsFallback
- MillisecondsOfficial
```

Use helper objects for normalized records where needed so timestamp precision and explicit category source can travel to merge logic without adding database columns.

Suggested shape:

```text
NormalizedArknightsGachaRecord
- ArknightsGachaRecord Record
- ArknightsGachaRecordSource Source
- ArknightsGachaTimestampPrecision TimestampPrecision
- bool HasExplicitCategoryId
- bool HasExplicitCategoryName
```

Exact names can change, but keep source/precision explicit.

### 5. Implement lightweight source detection

Function behavior:

- Parse root with `JsonDocument`.
- If root object has both `list` and `data`, hint can still choose by structural priority, but final import rejects.
- If `list` is array => Starward.
- Else if `data` is object => Xiaoheihe.
- Else if root object has timestamp-like group properties excluding `info` => Xiaoheihe.
- Else Starward default.

No full validation, no network.

### 6. Implement Starward / official parser

Required behavior:

- Root object + `list` array only.
- Reject root arrays.
- Reject mixed `list + data`.
- Empty list => legal empty result.
- Resolve single UID using:
  1. valid `info.uid`;
  2. unique non-empty record UID;
  3. current UID confirmation value.
- Reject UID conflict/multi UID before writing.
- Parse records with strict field rules:
  - case-insensitive Starward field names;
  - `pos`/`position`/`Position` accepted;
  - no `name`, `rank_type`, or `time` fallback.
- `rarity`: integer or integer string, range `0..5`.
- `gachaTs`: reasonable seconds or milliseconds. Seconds convert to `* 1000` with fallback precision; milliseconds preserve with official precision.
- `isNew`: strict bool/0/1 parser; invalid => null + warning.
- `Lang`: record first, info second, null if missing.

### 7. Implement Xiaoheihe parser

Required behavior:

- Reject if root has `list`.
- Accept `info + data`, bare timestamp root, and `info + root timestamp`.
- If `data` exists:
  - must be object;
  - read only data entries;
  - reject if root-level timestamp groups also exist.
- If `data` absent:
  - read root-level timestamp groups, skip `info`.
- Timestamp key only reasonable Unix seconds; invalid group skipped/warned.
- Group requires non-empty `p` and array `c`; invalid group skipped/warned.
- `c.length == 0` skipped; `>10` warning but parse entries.
- Entry requires `[0] charName` and `[1] rarity`.
- `rarity` integer/string range `0..5`, saved as-is.
- `isNew` optional strict parser; invalid/missing => null + warning.
- `Position = index`.
- `GachaTs = seconds * 1000` with seconds fallback precision.
- UID from `info.uid` number/string positive integer, otherwise current UID confirmation.
- `Lang = info.lang ?? "zh-cn"`.

### 8. Implement file-internal deduplication

Before DB merge:

- Group normalized records by `Uid + UnixSecond + Position + CharName + Rarity`.
- Prefer millisecond precision record over seconds fallback within a group.
- Fill empty optional fields from duplicates.
- Keep first non-empty value on conflicts; count/warn.
- Do not reject duplicate-containing files.

### 9. Implement category inference helper

Use cached `ArknightsGachaPool`.

Flow:

1. After parsing/dedup, check if any record has missing category and non-empty `PoolName` plus valid `GachaTs`.
2. If yes, call best-effort pool refresh once.
3. Load cached pools.
4. For each record needing category:
   - match exact pool name and time range with exactly one candidate;
   - map candidate to category id/name;
   - fill only missing category fields.
5. If both category fields present but look inconsistent, warn only.

Potential reuse:

- Existing `MatchGachaPool` and `GetGachaTypeFromPool` can inspire mapping, but category id/name mapping is new.
- Keep category inference mapping in one helper so official overwrite checks can recompute the same value.

### 10. Extend common insert/merge logic

Update `InsertGachaRecords` signature to accept source/precision metadata and summary counters, or add a wrapper that prepares plain records before calling existing SQL.

Requirements:

- Account Center sync passes source `Official` and millisecond precision.
- Starward official JSON passes source `Official` with per-record precision.
- Xiaoheihe passes source `Xiaoheihe` with seconds fallback.

Before the existing upsert:

- Normalize records.
- In a transaction, perform touched-identity timestamp repair:
  - incoming seconds fallback uses existing millisecond row when found;
  - incoming official millisecond upgrades existing seconds row;
  - if target millisecond row already exists, merge seconds row fillable fields into target, then delete seconds row.
- Ensure no full-table cleanup beyond touched identities.

Then upsert with conservative merge:

- Empty old category/pool/isNew/lang filled by new values.
- Non-empty conflicts keep old and count.
- Category official override:
  - If incoming source is official and has explicit category field(s), allow overwriting old category only when old category equals current inference result for that old row.
  - Otherwise keep old and count conflict.
- PoolName remains conservative; official source does not auto-overwrite non-empty old PoolName.

Implementation note:

- Existing SQL `ON CONFLICT DO UPDATE` may need to be replaced or supplemented for official category override and timestamp repair.
- Prefer keeping all related write operations in one SQLite transaction.
- Avoid string-concatenated user values; use Dapper parameters.

### 11. Update Account Center sync call site

`GetGachaLogByAccountCenterAsync` currently calls:

```text
InsertGachaRecords(list, out conflictCount)
```

Update it to pass official source/precision metadata and receive timestamp/category counters if needed.

Progress message may stay mostly unchanged; conflict warnings should still log without secrets.

### 12. Update import result toast

Keep existing `InAppToast.MainWindow?.Success(...)` style.

For empty import:

- warning/info toast that no importable records exist;
- return `0`.

For success:

- include source display;
- imported/parsed count;
- skipped group/record count with reason summary;
- file duplicate count;
- conflict count;
- category inference count;
- timestamp upgrade count;
- category override/warning count when non-zero.

Do not add a detail window.

### 13. Keep build.ps1 privacy cleanup and validate

Current modified `build.ps1` should be reviewed against PRD:

- cleanup before build;
- fixed files/directories only;
- `.cache` whole directory;
- `build/` path guard;
- warning and return for external output;
- no whole-output deletion;
- `Set-Content` for `version.ini` to avoid repeated `exe_path` lines.

If implementation edits it further, rerun PowerShell parse and diff check.

### 14. Manual validation

Use local sample files but do not commit them.

Minimum cases:

1. Starward official JSON from `xunfang_Data` imports successfully.
2. Xiaoheihe `info + data` imports successfully.
3. Xiaoheihe bare timestamp minimal JSON imports after UID confirmation.
4. Xiaoheihe `info + root timestamp` minimal JSON imports.
5. Missing UID with no current UID warns and returns.
6. User cancels missing UID confirmation => no import/no error.
7. UID conflict in Starward official JSON rejects entire import.
8. Mixed `list + data` rejects entire import.
9. File-internal duplicate records are merged in memory and warned.
10. Xiaoheihe seconds imported first, official milliseconds imported/synced later => no duplicate row; old row upgraded or merged/deleted.
11. Category inference fills missing fields when `PoolName + GachaTs` uniquely matches cached pool.
12. Category id/name mismatch warns but imports.
13. `PoolName` conflict keeps old value and reports.
14. Empty `list` and empty `data` are legal empty import and do not switch UID.
15. `build.ps1` parses and `git diff --check` passes.
16. Static review confirms `build.ps1` does not clean outside repository `build/`.

### 15. Build validation

Suggested command on Windows environment:

```powershell
dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64
```

If WSL/Windows path issues appear, follow project spec guidance and use a Windows-local verification copy/tooling path.

### 16. Finish and spec update

After implementation and validation:

- Update `.pi/project/spec/backend/arknights-gacha-account-center.md` with durable rules for:
  - Arknights import source chooser;
  - Xiaoheihe structures;
  - strict official import parsing;
  - category inference;
  - second/millisecond merge contract.
- Optionally update environment/build privacy spec if a suitable spec exists.
- Record manual validation results in task artifacts if needed.

## Rollback considerations

- No database schema migration is planned.
- If import merge logic causes issues, rollback can restore previous conservative upsert behavior, but new seconds/milliseconds dedup benefits would be lost.
- `build.ps1` cleanup only affects future builds and only known runtime files under repository `build/` output; existing current files remain until a future build or explicit user-approved cleanup.
