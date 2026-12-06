# Implementation Plan: 更新明日方舟寻访保底规则

## Preconditions

- 当前任务：`.pi/project/tasks/05-19-arknights-gacha-pity-rules`。
- 不提交 `nul`、`xunfang_Data/` 或构建输出。
- 不新增数据库字段/迁移。
- 不修改 Arknights JSON/Excel 导出模型或 source-generation context。
- 开始编码前运行：

```bash
python "./.trellis/scripts/task.py" start "05-19-arknights-gacha-pity-rules"
```

或等价命令把任务状态从 planning 切到 in_progress。

## Ordered Checklist

### 1. Add UI-only projection fields

Files:

- `src/Starward/Features/Gacha/GachaLogItemEx.cs`
- `src/Starward/Features/Gacha/GachaTypeStats.cs`

Tasks:

- [ ] Add `GachaLogItemEx.GachaPoolId` for runtime grouping.
- [ ] Add `GachaLogItemEx.GroupHeaderRightText` for `[N 抽]` separator text.
- [ ] Add `GachaTypeStats.ArknightsFirstTenGuaranteeText` or equivalent optional text field.
- [ ] Keep names explicit and nullable; no persistence/export wiring.

### 2. Populate runtime `GachaPoolId`

File:

- `src/Starward/Features/Gacha/ArknightsGachaService.cs`

Tasks:

- [ ] In `ToGachaLogItemEx`, after `MatchGachaPool`, assign `GachaPoolId = match?.GachaPoolId`.
- [ ] Do not add this field to `ArknightsGachaRecord` or export records.

### 3. Add grouping helpers

File:

- `src/Starward/Features/Gacha/ArknightsGachaService.cs`

Tasks:

- [ ] Add constants for `未知限定池` and `未知卡池` if useful.
- [ ] Add helper to get a stable concrete-pool key using `GachaPoolId -> PoolName -> fallback`.
- [ ] Add helper to get display pool name from `PoolName`, falling back to `未知卡池`.
- [ ] Add helper to compute current pity within a supplied list and reset rank.
- [ ] Keep helpers private/static where possible.

### 4. Update 6★ pity calculation for limited pools

File:

- `src/Starward/Features/Gacha/ArknightsGachaService.cs`

Tasks:

- [ ] In `GetGachaLogItemEx`, keep existing type-level loop for non-limited types.
- [ ] For `LimitedHeadhunting`, group typed items by concrete pool key and compute `Index`/6★ `Pity` independently per group.
- [ ] Preserve original chronological order inside each group.
- [ ] Do not alter standard/kernel/special behavior.

### 5. Update stats calculation for limited 5★ pity

File:

- `src/Starward/Features/Gacha/ArknightsGachaService.cs`

Tasks:

- [ ] In `GetGachaTypeStats`, detect `type.Value == ArknightsGachaType.LimitedHeadhunting`.
- [ ] For limited type:
  - [ ] Compute recent concrete pool from `list.Last()`.
  - [ ] Compute `stats.Pity_5` from recent pool’s current 6★ pity, preserving existing “0 if last item is 6★” behavior.
  - [ ] Compute 5★ item `Pity` independently per concrete limited pool, resetting on `RankType == 5` to preserve existing 5★已垫抽数 semantics.
  - [ ] Compute `stats.Pity_4` from recent pool’s current 5★ pity.
- [ ] For non-limited types, keep existing `stats.Pity_5`, `Average_5`, `stats.Pity_4`, and 5★ list pity logic.
- [ ] Keep `Average_5` formula unchanged except it uses the current `stats.Pity_5` value.

### 6. Add first-ten guarantee status

File:

- `src/Starward/Features/Gacha/ArknightsGachaService.cs`

Tasks:

- [ ] For every Arknights query type with records, compute recent concrete pool status.
- [ ] Use the latest record’s pool key as target.
- [ ] Take first 10 records in that concrete pool by current ascending list order.
- [ ] If any `RankType >= 5`, set text to `5★首次十连保底：已使用`; otherwise `5★首次十连保底：未使用`.
- [ ] Do not add an unknown state.

### 7. Add limited separator right text

Files:

- `src/Starward/Features/Gacha/ArknightsGachaService.cs`
- `src/Starward/Features/Gacha/GachaStatsCard.xaml`

Tasks:

- [ ] Compute concrete limited pool total counts from all records in the limited `list`.
- [ ] Pass counts into `CreateRarityListWithPoolSeparators` or equivalent helper.
- [ ] For limited separator rows, set `GroupHeaderRightText = "{N} 抽"`.
- [ ] Keep standard/kernel/special separator rows without right text.
- [ ] Modify both 6★ and 5★ separator XAML templates to render `[卡池名] [横线] [N 抽]`.
- [ ] Use existing theme resources and `WhiteSpaceStringToVisibilityConverter`.

### 8. Add first-ten status row in card

File:

- `src/Starward/Features/Gacha/GachaStatsCard.xaml`

Tasks:

- [ ] Add one Auto row before the separator/Pivot area.
- [ ] Bind a `TextBlock` to `WarpTypeStats.ArknightsFirstTenGuaranteeText`.
- [ ] Use `Visibility="{x:Bind WarpTypeStats.ArknightsFirstTenGuaranteeText, Converter={StaticResource WhiteSpaceStringToVisibilityConverter}}"`.
- [ ] Ensure `Pivot` and `Segmented_GachaItemList` row indices still line up.
- [ ] Keep existing commented top pity rows untouched unless row index adjustments require moving comments.

### 9. Review non-goals

- [ ] Confirm `ArknightsGachaRecord.cs` unchanged.
- [ ] Confirm `ArknightsGachaExportModels.cs` unchanged unless unrelated formatting was accidental.
- [ ] Confirm no `DatabaseService` migration changes.
- [ ] Confirm no source-generation context changes.

## Validation Commands

Run after implementation:

```bash
git diff --check
```

```powershell
./build.ps1
```

Use the repository build script for project generation/validation; do not replace it with ad-hoc `dotnet build` commands. If build fails due local restore/toolchain state rather than code, record exact error and the environment.

## Manual Validation Matrix

Using existing local Arknights fixtures or a controlled DB:

- [ ] Limited pool A and B: 6★ pity resets between pools.
- [ ] Limited pool A and B: 5★ displayed pity resets between pools.
- [ ] Standard/kernel/special: still use type-level pity.
- [ ] Limited top/list 6★ pity uses recent concrete limited pool.
- [ ] Limited top/list 5★ pity uses recent concrete limited pool.
- [ ] Limited 6★ and 5★ tabs show same `[N 抽]` for same pool.
- [ ] Non-limited separator rows do not show `[N 抽]`.
- [ ] All Arknights type cards show `5★首次十连保底：已使用/未使用` when records exist.
- [ ] First-ten status is based on current DB first 10 records only.
- [ ] Export generated after change has no added fields.

## Risk / Rollback Points

- `GetGachaLogItemEx` and `GetGachaTypeStats` are central to Arknights statistics; keep diffs small and localized.
- `GachaStatsCard.xaml` is shared by non-ZZZ gacha cards; optional text must default collapsed for other games.
- Separator XAML template is duplicated for 6★/5★ tabs; update both consistently.
- If implementation creates too much branching in `GetGachaTypeStats`, extract private helpers instead of duplicating loops.
