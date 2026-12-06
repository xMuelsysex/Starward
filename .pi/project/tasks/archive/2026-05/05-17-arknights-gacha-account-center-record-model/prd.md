# refactor: 明日方舟寻访记录对齐鹰角个人中心结构

## Goal

重构 Starward 的明日方舟寻访记录数据模型，使其以鹰角个人中心 Account Center 返回的官方字段和请求上下文作为 source of truth，而不是强行落入米哈游 `GachaLogItem` 的 `Id/GachaType/Time/RankType` 持久化结构。

## User Value

- 去除明日方舟记录中没有业务意义的 hash/动态数字 `gacha_type`。
- 保留鹰角个人中心原始字段，方便后续同步、导入和排查。
- 通过 `ArknightsGameResource` 本地卡池缓存，在查询/导出时动态派生卡池分类和具体 `gachaPoolId`。
- 维持现有 Starward 统计、列表、导出体验，但让明日方舟记录语义更符合其官方数据结构。

## Confirmed Requirements

### Source of truth

- 新建 `ArknightsGachaRecord` 作为明日方舟寻访记录唯一 source of truth。
- `ArknightsGachaRecord` 只保存鹰角个人中心官方字段和请求上下文：
  - `Uid`
  - `CategoryId`（映射 `gacha/cate` 返回的 `id` / history 请求参数 `category`，可空）
  - `CategoryName`（映射 `gacha/cate` 返回的 `name`，可空）
  - `PoolName`（映射 history `poolName`，可空）
  - `CharName`
  - `Rarity`（鹰角原始 0 基稀有度）
  - `IsNew`（可空）
  - `Position`（映射 history `pos`，第一阶段必须有）
  - `GachaTs`
  - `Lang`（可空）
- 不在记录表中持久化这些派生/非官方字段：
  - `Id`
  - `GachaType`
  - `GachaPoolId`
  - `RankType`
  - `Time`

### Uniqueness and ordering

- 新表唯一身份为：`Uid + Position + GachaTs + CharName`。
- 第一阶段不导入缺少 `pos/position` 的记录；无 `pos` 记录支持延后设计。
- 服务层读取顺序沿用旧明日方舟表行为：`GachaTs ASC, Position ASC`，新表无 `Id` 时用 `CharName ASC` 作为稳定兜底。

### Old table handling

- 旧测试阶段表不迁移。
- 数据库迁移删除：
  - `ArknightsGachaItem`
  - `ArknightsGachaCategory`
- 数据库迁移保留：
  - `ArknightsGachaInfo`（干员头像/元数据缓存）
- 用户重新通过鹰角个人中心同步或导入新格式数据。

### Pool metadata cache

- 新建 `ArknightsGachaPool` 本地缓存表，来源：
  - `https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/gamedata/excel/gacha_table.json`
- 第一阶段只缓存最小摘要字段：
  - `GachaPoolId`
  - `GachaPoolName`
  - `OpenTime`
  - `EndTime`
  - `GachaRuleType`
  - `GuaranteeName`
- 不缓存 `gachaPoolDetail`、`dynMeta`、颜色、linkage/limit 参数等未使用大字段。
- 若缓存为空则需要时下载；若最近成功刷新超过约 7 天则机会性刷新；失败时使用旧缓存；无缓存时只用 `CategoryName/PoolName` 启发式分类。

### Derived `GachaPoolId`

查询/导出时只在确定匹配时返回 `GachaPoolId`：

1. `PoolName == GachaPoolName` 完全相等。
2. `recordTimeSeconds = GachaTs / 1000`。
3. `OpenTime <= recordTimeSeconds <= EndTime`。
4. 候选数量恰好为 1。

否则 `GachaPoolId = null`，不做模糊猜测。

### Derived `GachaType`

`GachaType` 查询/统计/导出时动态派生，不持久化。

取值：

- `0` = 未知/未分类寻访
- `1` = 标准寻访
- `2` = 限定寻访
- `3` = 中坚寻访
- `4` = 特殊寻访

初始分类规则：

- `1` 标准寻访：`NORM`、`DOUBLE` / 标准选调、明确标准/常驻标准名称。
- `2` 限定寻访：`LIMITED`、明确限定名称。
- `3` 中坚寻访：`CLASSIC`、`FESCLASSIC`、`CLASSIC_DOUBLE`、`CLASSIC_ATTAIN`、中坚选调 / 中坚甄选。
- `4` 特殊寻访：`LINKAGE`、`SPECIAL`、`ATTAIN`、`RETURN`、其他明确不是标准/限定/中坚的活动寻访。

优先级：

1. 匹配到的 pool metadata。
2. `CategoryName`。
3. `PoolName` 关键词。
4. 未知 `0`。

`GachaType = 0` 的记录可展示、可导出，但不参与标准/限定/中坚/特殊保底统计。

### Import

第一阶段导入每条记录必须能确定：

- `Uid`：来自 `info.uid`、记录 `uid`，或用户确认导入到当前选中 UID。
- `charName`：可从 `name` fallback。
- `rarity`：可从 `rank_type - 1` fallback；接受范围 `0..5`，`rank_type` fallback 范围 `1..6`。
- `gachaTs`：可从 `time` fallback；无时区字符串按 UTC+8 解析，带时区字符串按自带时区解析。
- `pos`：可从 `position` fallback。

缺少上述任一项的记录跳过并报告原因。

可选导入字段：

- `poolName` / `pool_name`
- `isNew` / `is_new`
- `category_id` / `category` / `CategoryId`
- `category_name` / `CategoryName`
- `lang`

导入 merge/upsert 对同一唯一身份只做补全：新非空填旧空，新空不覆盖旧非空，冲突保留旧值并报告，不新增 `ImportSource` 字段。

### Export

导出时由用户选择模式。

#### Official mode

只导出官方字段/请求上下文：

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

元数据标记：

- `export_mode = official`
- `contains_derived_fields = false`

#### Derived mode

在 official 字段基础上追加 Starward 派生字段：

- `gacha_type`
- `gacha_type_name`
- `gacha_pool_id`
- `rank_type`
- `time`

元数据标记：

- `export_mode = derived`
- `contains_derived_fields = true`

## Out of Scope

- 不迁移旧测试阶段 `ArknightsGachaItem` 数据。
- 不支持无 `pos` 记录导入（后续单独设计）。
- 不把 `GachaType` / `GachaPoolId` 持久化到记录表。
- 不做模糊卡池 ID 匹配。
- 不保存、不打印、不导出 `x-account-token`、`x-role-token`、Cookie 或 raw headers。
- 不实现新的游戏本地自动读取来源；那属于原 `05-15-arknights-in-game-gacha-source` 研究任务。

## Acceptance Criteria

- [ ] 数据库新增 `ArknightsGachaRecord` 和 `ArknightsGachaPool`，删除旧 `ArknightsGachaItem` / `ArknightsGachaCategory`，保留 `ArknightsGachaInfo`。
- [ ] 明日方舟同步写入 `ArknightsGachaRecord`，不再写旧表。
- [ ] 记录表不包含 `Id/GachaType/GachaPoolId/RankType/Time` 持久化字段。
- [ ] 记录唯一约束为 `Uid + Position + GachaTs + CharName`。
- [ ] 查询/统计动态派生 `RankType/Time/GachaType/GachaPoolId`。
- [ ] `GachaType=0` 记录可见可导出但不参与保底统计。
- [ ] 卡池缓存只保存最小摘要字段并按确定匹配规则派生 `GachaPoolId`。
- [ ] 导入支持官方字段和约定 fallback；缺少必需字段时跳过并报告。
- [ ] 导出支持 official 与 derived 两种模式，由用户选择。
- [ ] 构建通过；手动测试文档覆盖同步、导入、导出、统计和旧表删除行为。

## Technical Notes

- Current code to refactor:
  - `src/Starward.Core/Gacha/Arknights/*`
  - `src/Starward/Features/Gacha/ArknightsGachaService.cs`
  - `src/Starward/Features/Database/DatabaseService.cs`
  - `src/Starward/Features/Gacha/GachaLogPage.xaml(.cs)` export/import entry points if mode selection is needed.
- Existing specs to update after implementation:
  - `.pi/project/spec/backend/arknights-gacha-account-center.md`
