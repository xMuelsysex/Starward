# Design: 明日方舟寻访分类与 6★保底作用域修复

## Scope

本设计实现当前任务已确认的差异修复，不做数据库迁移，不新增 `ArknightsGachaRecord` 持久化字段，不修改官方同步接口字段结构，不改变其他游戏的通用统计卡文案。

修改范围集中在：

- `src/Starward/Features/Gacha/ArknightsGachaService.cs`
- 必要时复用同一 partial class 中 `ArknightsGachaService.Import.cs` 对分类 helper 的调用。

## Current problem

Starward 当前 `ArknightsGachaType` 同时承担：

1. UI 展示分类；
2. 导出派生分类；
3. 导入时缺失 category 的补全；
4. 6★概率提升计次作用域。

PRTS/官方规则显示这些语义不总是一一对应：

- `CLASSIC_ATTAIN_*` 展示/获取规则接近中坚，但 6★计次应按具体池独立。
- `LINKAGE_*`、`ATTAIN_*`、`RETURN_*` 展示可为特殊，但互不共享 6★计次。
- `SPECIAL_* / 定向甄选` 资源前缀像特殊，但官方/PRTS 口径是标准寻访。
- `NORM_6_0_4 / 地生五金` 资源前缀像标准，但官方口径是限定寻访。

## Architecture

### Display classification

保留现有四类显示枚举：

- `StandardHeadhunting`
- `LimitedHeadhunting`
- `KernelHeadhunting`
- `SpecialHeadhunting`

新增/调整运行时派生规则：

- `NORM_6_0_4` 强制为限定寻访。
- 池名/ID 命中 `定向甄选` / `SPECIAL_*` rule `8` 时按标准寻访处理（用户已决策）。
- `联合行动` 文本兜底归标准。
- `前路回响` 文本兜底归标准。
- `归航` 文本兜底归特殊。

`GetDisplayGachaType(...)` 继续作为派生展示/导出/导入补分类入口，避免大范围调用点改动。

### 6★ pity scope

新增运行时 helper 表达 6★计次作用域，不持久化：

```text
GetSixStarPityScopeKey(GachaLogItemEx item)
```

推荐 key 形态：

- ordinary standard: `type:1`
- ordinary kernel: `type:3`
- isolated concrete pool: `pool:<gachaPoolId or poolName>`
- unknown fallback concrete pool: existing `GetPoolGroupKey(...)` fallback

隔离池判定建议使用 `GachaPoolId` 优先：

- `NORM_6_0_4`：独立限定池。
- `LIMITED_*`：独立池。
- `LINKAGE_*`：独立池。
- `ATTAIN_*`：独立池。
- `CLASSIC_ATTAIN_*`：独立池。
- `RETURN_*`：独立池。
- 未知特殊池保守按具体池独立，避免错误共享。

普通共享池：

- 标准共享：`NORM_*`（排除 `NORM_6_0_4`）、`SINGLE_*`、`DOUBLE_*`、`SPECIAL_* / 定向甄选`。
- 中坚共享：`CLASSIC_*`、`FESCLASSIC_*`、`CLASSIC_DOUBLE_*`。

### Statistics data flow

`GetGachaLogItemEx(uid)`：

1. 先投影每条记录的 display `GachaType` 与 `GachaPoolId`。
2. 按 `GetSixStarPityScopeKey` 分组设置 6★ `Index`/`Pity`，而不是按 display type 大类直接累计。
3. 未知分类记录仍不参与统计（沿用 `QueryGachaTypes` 过滤）。

`GetGachaTypeStats(uid)`：

1. 仍按 display type 生成统计卡。
2. 计算当前 6★ pity 时，从当前 display type list 的最后一条记录获取其 6★ scope key，只在同 scope 内计算当前垫抽。
3. 创建 6★列表可按需要显示分隔符。限定池已有分隔符与池总抽数；本次不强制给所有隔离池加总抽数，避免 UI 扩张。
4. 5★列表：隐藏明日方舟通用 `Pity` 汇总行；保留具体 5★记录列表和首十保障状态。

### 5★ first-ten guarantee

现有 `GetFirstTenGuaranteeText(list, isLimitedHeadhunting)` 只对限定使用具体池分组，对非限定使用池名/ID 分组。后续应简化为总是以具体池分组：

- 明日方舟首十保障是“每个新寻访池限一次”，与展示分类无关。
- 使用 `GetConcretePoolGroupKey(item)`（无需 limited 参数）即可。

## Compatibility

- 不新增数据库字段，不改变已有 SQLite schema。
- 不修改外部同步 API 或 import/export 文件格式字段结构。
- Derived export 的 `gacha_type` 仍为四类数字，但 `地生五金` 与 `定向甄选` 会按官方口径覆盖资源前缀。
- `ArknightsGachaType` 枚举不新增细分类型，避免 UI 和通用统计组件扩张。
- 未知记录保持可显示/可导出，但不参与四类统计卡。

## Trade-offs

- 不实现 150 抽标准选调/中坚选调/定向选调目标保底；当前任务只修正 rarity pity 与展示分类。
- 不为新手池/新年特别十连做专门实现；公开资源缺少明确样本，记录为后续样本驱动。
- 对未知特殊池按具体池隔离，比错误共享更安全；代价是如果未来出现官方明确共享的特殊池，需要再加白名单。

## Rollback

本次为运行时派生逻辑修改，回滚只需恢复 `ArknightsGachaService.cs` 相关 helper 和统计计算逻辑；无数据库回滚。
