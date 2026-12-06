# Implement: 明日方舟寻访分类与 6★保底作用域修复

## Pre-implementation checklist

- [x] 已读取 `prd.md`、`design.md`。
- [x] 已读取 `trellis-before-dev`。
- [x] 已读取相关 spec：
  - `.pi/project/spec/backend/arknights-gacha-account-center.md`
  - `.pi/project/spec/backend/index.md`
  - `.pi/project/spec/backend/quality.md`
  - `.pi/project/spec/backend/database.md`
  - `.pi/project/spec/backend/type-safety.md`
  - `.pi/project/spec/shared/index.md`
  - `.pi/project/spec/shared/code-quality.md`
  - `.pi/project/spec/shared/typescript.md`
  - `.pi/project/spec/shared/timestamp.md`
  - `.pi/project/spec/guides/index.md`
- [x] 已确认不需要数据库迁移。
- [x] 已确认不做 git commit / push / PR。

## Implementation steps

1. Update display classification helpers in `ArknightsGachaService.cs`.
   - Add explicit `NORM_6_0_4` limited exception.
   - Add `SPECIAL_*` / rule `8` / `定向甄选` standard exception.
   - Move `联合行动` to standard text fallback.
   - Add `前路回响` to standard text fallback.
   - Add `归航` to special text fallback.

2. Add runtime 6★ pity scope helpers.
   - Shared standard scope for ordinary standard and `定向甄选`.
   - Shared kernel scope for ordinary kernel.
   - Concrete pool scope for limited/linkage/attain/classic-attain/return/unknown special.
   - Prefer `GachaPoolId`; fallback to trimmed `PoolName`; final fallback to existing unknown pool keys.

3. Update `GetGachaLogItemEx` pity assignment.
   - Replace display-type-only loop with grouping by 6★ pity scope key.
   - Preserve `Index`/`Pity` semantics inside each scope.

4. Update `GetGachaTypeStats` current pity calculations.
   - Use current display list only for aggregate counts/ratios.
   - Use recent item's 6★ scope key to select current 6★ scope subset.
   - Keep 5★ `SetFiveStarPity` on concrete-pool grouping if needed for list item interval display.
   - Hide Arknights 5★ generic `Pity` row by not inserting the `List_4` summary row.
   - Keep 6★ generic `Pity` row.
   - Keep `ArknightsFirstTenGuaranteeText`.

5. Update first-ten guarantee helper.
   - Always use concrete pool grouping, not limited-only grouping.

6. Update task/spec notes if implementation reveals durable convention.

## Validation plan

Run focused non-destructive checks:

- `git diff --check`
- `python .trellis/scripts/task.py validate 05-20-05-20-arknights-prts-rule-diff`
- Prefer repository build script if practical: `powershell.exe -NoProfile -ExecutionPolicy Bypass -File ./build.ps1`
  - If not practical in this environment, record reason and run the closest available compile check.

Manual/code review matrix:

- `NORM_6_0_4` maps display/export/category to limited and concrete 6★ scope.
- `SPECIAL_*` / `定向甄选` maps display/export/category to standard and standard 6★ scope.
- `LINKAGE_*`, `ATTAIN_*`, `CLASSIC_ATTAIN_*`, `RETURN_*` use concrete 6★ scope.
- `CLASSIC_ATTAIN_*` display remains kernel.
- `联合行动` fallback standard.
- `前路回响` fallback standard.
- `归航` fallback special.
- Arknights 5★ list does not insert top generic `Pity` row; 6★ list still does.

## Rollback points

- Classification helper changes can be reverted independently from pity scope helper changes.
- Statistics row insertion change can be reverted independently if UI review dislikes hidden 5★ summary row.
- No database rollback required.
