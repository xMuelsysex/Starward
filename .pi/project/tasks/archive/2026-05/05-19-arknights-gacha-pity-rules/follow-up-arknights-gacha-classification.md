# Follow-up: 明日方舟卡池分类与保底作用域重构

> 本文记录本次从 PRTS《寻访规则》与公开 `gacha_table.json` 核对 Starward 明日方舟寻访统计时发现、但**不纳入当前任务**的后续修改点。可直接作为新 Trellis 任务的 PRD/调研输入。

## 背景

当前任务 `.pi/project/tasks/05-19-arknights-gacha-pity-rules` 只修正：

- 限定寻访不同具体限定池之间不继承 6★/5★已垫抽数。
- 所有明日方舟统计卡额外展示每个具体池“5★首次十连保底：已使用/未使用”。
- 不改变数据库结构、导入导出字段、官方同步接口或 JSON source-generation context。

调研 PRTS《寻访规则》后发现，Starward 现有 `GachaType` 同时承担了：

1. UI 展示分类；
2. 获取规则分类（标准获取规则 / 中坚获取规则）；
3. 6★概率提升计次/继承作用域；
4. 导出派生分类；

这些语义并不总是一一对应，导致一些卡池分类或保底统计可能不准确。

## 已核对资料

- PRTS《寻访规则》：`https://prts.wiki/w/%E5%AF%BB%E8%AE%BF%E8%A7%84%E5%88%99`
- 官方公告《部分寻访规则调整说明》：`https://ak.hypergryph.com/news/2023033352`
- 官方公告《[限定寻访]【地生五金】限时寻访开启》：`https://ak.hypergryph.com/news/2020012811`
- 公开资源 `gacha_table.json`：`https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/gamedata/excel/gacha_table.json`

注意：PRTS 页面本身声明“仅供辅助理解，实际寻访规则请以官方寻访规则原文为准”。后续任务应优先采用官方公告和游戏资源，并记录冲突处理策略。

## 当前 Starward 相关代码入口

- `src/Starward/Features/Gacha/ArknightsGachaService.cs`
  - `GetGachaLogItemEx(long uid)`：投影记录并计算 6★ `Pity`。
  - `GetGachaTypeStats(long uid)`：生成统计卡，计算 6★/5★统计与列表。
  - `MatchGachaPool(...)`：用 `PoolName + GachaTs` 匹配运行时 `ArknightsGachaPool`。
  - `GetDisplayGachaType(...)`：派生展示分类。
  - `GetGachaTypeFromPool(...)`：按 `GachaPoolId` 前缀 / `GachaRuleType` 分类。
  - `GetGachaTypeFromText(...)`：按 `CategoryName` / `PoolName` 关键词兜底分类。
- `src/Starward.Core/Gacha/Arknights/ArknightsGachaType.cs`
  - 当前只有 `Unknown / Standard / Limited / Kernel / Special` 四个统计分类。
- `src/Starward.Core/Gacha/Arknights/ArknightsGachaPool.cs`
  - 缓存字段仅有 `GachaPoolId / GachaPoolName / OpenTime / EndTime / GachaRuleType / GuaranteeName`。
- `src/Starward/Features/Gacha/ArknightsGachaService.Import.cs`
  - `TryInferCategory(...)` 和 `GetLimitedCategory(...)` 会根据派生类型补全导入缺失 category。

## 公开资源中观察到的 `gachaRuleType` / 前缀

| `gachaRuleType` | 前缀示例 | Starward 当前分类 | 备注 |
| ---: | --- | --- | --- |
| 0 | `NORM_*` | 标准寻访 | 基本正确，但首开 `地生五金` 是例外。 |
| 1 | `LIMITED_*` | 限定寻访 | 基本正确。 |
| 2 | `LINKAGE_*` | 特殊寻访 | 联动寻访；保底计次不应与其他特殊池互通。 |
| 3 | `ATTAIN_*` | 特殊寻访 | 跨年欢庆；保底计次不应与其他寻访互通。 |
| 4 | `CLASSIC_*` | 中坚寻访 | 基本正确。 |
| 5 | `SINGLE_*` | 标准寻访 | 限时标准/定向选调，6★概率提升计次属于标准寻访范围。 |
| 6 | `FESCLASSIC_*` | 中坚寻访 | 基本正确。 |
| 7 | `CLASSIC_ATTAIN_*` | 中坚寻访 | 跨年欢庆·中坚；适用中坚获取规则，但 6★概率计次不应与其他中坚池互通。 |
| 8 | `SPECIAL_*` | 特殊寻访 | 当前主要是 `定向甄选`；与 PRTS/公告“为标准寻访”存在冲突。 |
| 9 | `DOUBLE_*` | 标准寻访 | 常驻标准/标准选调，基本正确。 |
| 10 | `CLASSIC_DOUBLE_*` | 中坚寻访 | 常驻中坚/中坚选调，基本正确。 |
| 11 | `RETURN_*` | 特殊寻访 | 归航寻访；保底计次不应与其他特殊池互通。 |

## 后续待处理问题

### 1. 拆分“展示分类”和“保底计次作用域”

当前 Starward 按 `GachaType` 计算保底：标准/限定/中坚/特殊各自一套累计逻辑。PRTS 和公告显示：

- 标准寻访：不同标准池之间 6★概率提升计次互通。
- 中坚寻访：中坚寻访范围内生效。
- 限定寻访：不同具体限定池之间不互通，结束清零。
- 联动寻访：不累计到其他寻访，结束清零。
- 跨年欢庆（含中坚）：不累计到其他寻访，结束清零。
- 新年特别十连：不累计到任意标准寻访，且 10 次内必得 6★。
- 归航寻访：不同归航寻访之间不互通，结束清零。

因此后续任务建议新增运行时概念：

```text
DisplayGachaType      UI/统计卡分类：标准 / 限定 / 中坚 / 特殊
PityScopeKey          6★概率提升计次作用域
FirstTenScopeKey      首十 5★保底作用域
AcquisitionRuleType   获取规则：标准获取规则 / 中坚获取规则（如果 UI 需要）
```

不一定要新增持久化字段；优先继续使用运行时派生字段，避免数据库迁移。

### 2. 特殊寻访不应全部按 `SpecialHeadhunting` 类型累计保底

当前 `SpecialHeadhunting` 若统一累计，会把不同特殊池混在一起。PRTS 中多类特殊寻访都明确“不与其他寻访互通”。建议后续改为：

- `LINKAGE_*`：按具体池独立 6★垫抽。
- `ATTAIN_*`：按具体池独立 6★垫抽。
- `CLASSIC_ATTAIN_*`：展示可仍考虑中坚，但 6★垫抽按具体池独立。
- `RETURN_*`：按具体池独立 6★垫抽。
- `SPECIAL_*`：需先决策 `定向甄选` 是否应作为标准展示/标准保底作用域；见问题 4。

### 3. `地生五金` 首开被公开资源标成 `NORM_6_0_4`，但官方/PRTS 为限定寻访

观察：

- `gacha_table.json` 中：
  - 首开 `地生五金`：`NORM_6_0_4`, `gachaRuleType = 0`。
  - 复刻 `地生五金`：`LIMITED_16_0_1`, `gachaRuleType = 1`。
- 官方公告明确：首开 `地生五金` 为【限定寻访】，且与标准寻访累计次数互不影响。
- PRTS 也将 `地生五金` 作为第一次限定寻访说明。

后续建议：

- 在 `GetGachaTypeFromPool(...)` 或更上层派生逻辑中对 `GachaPoolId == "NORM_6_0_4"` / `PoolName == "地生五金"` 且时间范围匹配的首开记录做限定寻访特判。
- 若只用 `PoolName` 特判，要避免误伤复刻或同名未来数据；优先使用 `GachaPoolId`。
- 对该特判补充注释，说明上游资源和官方分类冲突。

### 4. `定向甄选` 分类存在冲突，需要产品决策

观察：

- 公开资源：`SPECIAL_*`, `gachaRuleType = 8`, 池名 `定向甄选`。
- PRTS/活动公告示例：`本次活动【定向甄选】寻访为【标准寻访】`。
- 当前 Starward 按公开资源会显示为 `特殊寻访`。

待决策问题：

1. UI 统计卡是否应把 `定向甄选` 显示在“标准寻访”而不是“特殊寻访”？
2. 6★概率提升计次是否应与标准寻访互通？还是按游戏资源 `SPECIAL_*` 作为独立池？
3. 导出派生 `gacha_type` 是否应跟 UI 展示一致，还是保留资源规则类型派生？

推荐后续调研官方公告原文，并优先采用官方寻访规则。如果公告明确为标准寻访且没有“不互通”说明，倾向：

- UI 展示为标准寻访；
- 6★概率提升计次纳入标准寻访范围；
- 但保留注释说明 `gacha_table.json` 使用 `SPECIAL_*`。

### 5. 文本兜底分类关键词需要修正

当池缓存缺失、匹配失败，或导入数据缺少可精确匹配字段时，Starward 会退回 `CategoryName` / `PoolName` 文本关键词。当前兜底存在问题：

- `联合行动` 当前在特殊关键词中，但 PRTS 将其列为标准寻访分支。
- `前路回响` 当前没有兜底关键词；公开资源是 `NORM_*`，缓存失败时可能变未知。
- `归航` 当前因 `RETURN` 可通过资源分类为特殊，但文本兜底没有明确中文关键词。
- `定向甄选` 当前若按 `SPECIAL`/`定向寻访` 判断，可能分到特殊；需等问题 4 决策。
- `地生五金` 应按官方限定寻访特判；仅靠 `NORM_*` 会错分。

建议后续更新 `GetGachaTypeFromText(...)`，并为关键词优先级加注释和测试/手工验证矩阵。

### 6. `CLASSIC_ATTAIN_*`（跨年欢庆·中坚）语义需要细分

PRTS 对“跨年欢庆·中坚寻访”的描述：

- 适用中坚获取规则。
- 6★概率提升计次与其他任意寻访互不影响。

当前 Starward 将 `CLASSIC_ATTAIN_*` 映射为 `KernelHeadhunting`，这对“中坚获取规则/展示分类”可能合理，但若按中坚类型累计 6★垫抽则不合理。

建议后续拆分：

```text
DisplayGachaType = KernelHeadhunting
PityScopeKey = concrete pool id/name
AcquisitionRuleType = Kernel
```

### 7. 5★“已垫抽数”文案语义需要重命名或调整

PRTS 中明日方舟 5★保障是“每个新寻访池前 10 抽内必得一名 5★或以上干员，每个寻访池限一次”，不是持续循环的 5★垫抽机制。

当前 Starward 仍会在 5★列表插入 `Lang.GachaStatsCard_Pity` 保底行，并显示类似“5★已垫抽数”的数字。这个数字更准确地说是“距上次 5★的抽数/历史间隔统计”，不应被理解为未来必出的持续保底。

本次任务决定：先保留现有 5★数字，并额外显示“5★首次十连保底：已使用/未使用”；不在当前任务删除或重命名现有 5★行。

后续建议：

- 将 5★列表头部文案从“保底/已垫抽数”改成更准确的“距上次 5★抽数”或类似表达。
- 或仅保留首十保底状态，把 5★数字降级为历史统计项。
- 修改时注意 `GachaStatsCard` 是通用统计卡，避免影响原神/星铁/绝区零等其他游戏的 4★/5★保底展示。

### 8. `新年特别十连寻访` 与新手池等数据来源需要再查

PRTS 列出：

- 新人特惠寻访：限 21 次，次数内必得至少 1 名 6★，且至少 1 名 5★以上。
- 新年特别十连寻访：10 次内必得 6★。

当前公开 `gacha_table.json` 样本中未通过关键词直接找到 `新人/新手/新年特别`。后续需要确认：

- Account Center 历史接口是否会返回这些池；
- 如果返回，`PoolName / CategoryName / GachaPoolId` 是什么；
- Starward 是否需要统计这些池；
- 若无法从历史接口拿到这些池，是否只记录为“不处理”。

## 建议的新任务范围

建议新任务标题：

```text
research/feat: 明日方舟卡池分类与保底作用域重构
```

建议目标：

- 明确 Starward 明日方舟中“展示分类”和“6★概率提升计次作用域”的规则。
- 修正已确认的错分卡池（至少 `地生五金` 首开、文本兜底 `联合行动/前路回响/归航`）。
- 对特殊寻访和跨年中坚等不互通池按具体池独立计算 6★垫抽。
- 决策并实现 `定向甄选` 的展示分类与保底作用域。
- 重命名或调整明日方舟 5★“已垫抽数/保底”文案，避免暗示持续循环保底。
- 尽量不新增数据库字段；优先运行时派生。
- 不改官方同步接口和原始记录结构。

## 建议验收标准草案

- [ ] `NORM_6_0_4 / 地生五金` 首开记录显示/统计为限定寻访，且不与标准寻访继承 6★垫抽。
- [ ] `LIMITED_*` 继续显示为限定寻访，并按具体池独立 6★垫抽。
- [ ] `LINKAGE_*` 联动寻访不与其他特殊池继承 6★垫抽。
- [ ] `ATTAIN_*` 跨年欢庆不与其他特殊池继承 6★垫抽。
- [ ] `CLASSIC_ATTAIN_*` 跨年欢庆·中坚不与普通中坚池继承 6★垫抽。
- [ ] `RETURN_*` 归航寻访不与其他特殊池继承 6★垫抽。
- [ ] `SINGLE_* / DOUBLE_* / NORM_*`（除已确认限定例外）仍按标准寻访范围累计 6★垫抽。
- [ ] `CLASSIC_* / FESCLASSIC_* / CLASSIC_DOUBLE_*` 仍按中坚寻访范围累计 6★垫抽。
- [ ] 文本兜底中 `前路回响` 能归入标准寻访。
- [ ] 文本兜底中 `联合行动` 不再被归入特殊寻访，除非后续决策另有依据。
- [ ] 文本兜底中 `归航` 能归入特殊寻访。
- [ ] `定向甄选` 的分类和保底作用域有明确决策，并在代码注释或 spec 中记录冲突依据。
- [ ] 明日方舟 5★数字展示不再使用会暗示持续循环保底的文案。
- [ ] 不新增数据库迁移或 `ArknightsGachaRecord` 字段，除非新任务另行明确批准。
- [ ] 构建通过，`git diff --check` 通过。

## 后续任务开始前建议调研问题

1. `定向甄选` 是否官方明确继承标准寻访 6★概率提升计次？
2. `联合行动`、`前路回响` 的 6★概率提升计次是否明确与标准寻访互通？
3. Account Center 历史接口是否返回新手池/新年特别十连记录？如果返回，字段形态是什么？
4. 是否需要在 UI 中显示更细的子类型，还是只在内部修正 `PityScopeKey`？
5. 明日方舟 5★历史数字应重命名为“距上次 5★抽数”，还是隐藏并只保留首十保底状态？
6. 导出派生字段 `gacha_type` 是否应该表达 UI 展示分类，还是表达游戏资源 `gachaRuleType` 的大类？

## 推荐实现方向

保持 KISS/YAGNI：

1. 不改数据库，不新增持久化字段。
2. 在 `GachaLogItemEx` 或 Arknights 专用 helper 中增加运行时派生的 `PityScopeKey` / `ConcretePoolKey` 概念。
3. 将 `GetDisplayGachaType(...)` 与 `GetPityScopeKey(...)` 分离。
4. 用 `GachaPoolId -> PoolName -> fallback` 生成具体池 key。
5. 对官方确认冲突项（如首开 `地生五金`）做小范围显式特判，并加注释说明来源。
6. 为文本兜底添加最少必要关键词，不做模糊匹配。
