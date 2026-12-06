# research: 明日方舟 PRTS 寻访规则差异核对

## Goal

核对 PRTS《寻访规则》、上一轮 follow-up 记录与 Starward 当前明日方舟寻访分类/保底统计实现，形成可执行的差异清单和后续修复决策输入。

## User Value

- 避免 Starward 明日方舟寻访统计中卡池展示分类、6★概率提升计次作用域、5★首十保障文案与公开规则不一致。
- 在动代码前先明确哪些是已确认错误、哪些需要产品决策、哪些仅记录为暂不处理。

## Confirmed Inputs

- PRTS 页面：`https://prts.wiki/w/%E5%AF%BB%E8%AE%BF%E8%A7%84%E5%88%99`
- 上一轮 follow-up：`.pi/project/tasks/archive/2026-05/05-19-arknights-gacha-pity-rules/follow-up-arknights-gacha-classification.md`
- 本任务调研记录：
  - `research/gacha-table-scan.md`
  - `research/prts-starward-diff.md`
- Starward 相关入口：
  - `src/Starward/Features/Gacha/ArknightsGachaService.cs`
  - `src/Starward/Features/Gacha/ArknightsGachaService.Import.cs`
  - `src/Starward.Core/Gacha/Arknights/ArknightsGachaType.cs`
  - `.pi/project/spec/backend/arknights-gacha-account-center.md`

## Confirmed Findings

- `NORM_6_0_4 / 地生五金`：公开资源按 `NORM`/规则 `0`，官方公告明确为限定寻访。
- `SPECIAL_* / 定向甄选`：公开资源按 `SPECIAL`/规则 `8`，PRTS 与多个官方公告明确为标准寻访。
- `LINKAGE_*`、`ATTAIN_*`、`CLASSIC_ATTAIN_*`、`RETURN_*`：PRTS/官方均说明 6★概率提升计次不与其他寻访互通；Starward 当前除限定外按展示大类累计，会混用特殊或中坚范围。
- 文本兜底：`联合行动` 当前会落入特殊但官方为标准；`前路回响` 缺少标准关键词；`归航` 缺少特殊关键词。
- 5★展示：明日方舟是每个新池前 10 抽内 5★或以上保障，当前仍有通用 `Pity` 行，语义容易误导。

## Requirements

- 对照 PRTS 中以下规则与 Starward 当前实现：
  - 标准寻访、中坚寻访、限定寻访、特殊寻访。
  - 联动寻访、跨年欢庆寻访、跨年欢庆·中坚寻访、归航寻访。
  - 联合行动、前路回响、定向甄选。
  - 新人特惠寻访、新年特别十连寻访。
  - 6★概率提升计次继承/清零范围。
  - 每个新寻访池前 10 抽 5★或以上保障。
- 标出 Starward 中已经和 PRTS/公开资源/官方规则不一致的点。
- 标出上一轮 follow-up 已提及但仍待确认或待决策的点。
- 不在未经用户确认前实现代码改动。

## Acceptance Criteria

- [ ] 输出一份按“已确认差异 / 需产品决策 / 可能无需处理 / 证据不足”分组的差异清单。
- [ ] 每个差异项包含：PRTS 要点、Starward 当前实现、影响范围、推荐处理。
- [ ] 明确 `定向甄选` 是否作为本次后续修复范围的关键产品决策。
- [ ] 明确本任务是否只做调研，还是进入实现修复。
- [ ] 若进入实现，另行补充 `design.md` 与 `implement.md`，并在用户批准后 `task.py start`。

## Out of Scope Unless Approved

- 数据库迁移或新增 `ArknightsGachaRecord` 持久化字段。
- 修改官方同步接口字段结构。
- 修改通用 `GachaStatsCard` 对原神/星铁/绝区零等游戏的保底文案。
- Git commit / push / PR。

## Decisions

- `定向甄选` 采用 PRTS/官方公告口径：作为标准寻访处理；后续修复中应覆盖 `gacha_table.json` 的 `SPECIAL_*` / rule `8` 资源口径。
- 本任务继续进入实现修复；实现前补齐 `design.md` 与 `implement.md` 并启动任务。
- 明日方舟 5★列表隐藏通用 `Pity/已垫` 汇总行，只保留 `5★首次十连保底：已使用/未使用` 状态，避免与顶部已垫抽数重复或暗示循环 5★保底。

## Open Questions

- 暂无阻塞实现的问题。
