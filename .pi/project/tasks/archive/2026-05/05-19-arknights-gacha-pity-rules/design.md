# Design: 更新明日方舟寻访保底规则

## Scope

本设计只修改明日方舟寻访统计与 UI 展示层：

- `src/Starward/Features/Gacha/ArknightsGachaService.cs` 的运行时统计投影。
- `src/Starward/Features/Gacha/GachaLogItemEx.cs` 的 UI-only 分隔行字段。
- `src/Starward/Features/Gacha/GachaTypeStats.cs` 的 UI-only 首次十连保底状态字段。
- `src/Starward/Features/Gacha/GachaStatsCard.xaml` 的统计卡展示布局。

不修改：

- `ArknightsGachaRecord` 持久化模型。
- SQLite schema / migration。
- Account Center 同步接口。
- Arknights JSON / Excel 导出字段。
- JSON source-generation context。

## Current Code Facts

- `ArknightsGachaService.GetGachaLogItemEx(long uid)` 当前先把 `ArknightsGachaRecord` 投影成 `GachaLogItemEx`，再按 `QueryGachaTypes` 中的 `GachaType` 顺序累计 6★ `Pity`。
- `ArknightsGachaService.GetGachaTypeStats(long uid)` 当前按 `GachaType` 获取列表后：
  - `List_5` 是 6★列表。
  - `List_4` 是 5★列表。
  - `Pity_5` 表示 6★当前垫抽。
  - `Pity_4` 表示 5★当前垫抽。
  - 明日方舟会在两个列表头部插入一条 `Name = Lang.GachaStatsCard_Pity` 的现有保底行。
- 当前 `GachaStatsCard.xaml` 顶部 4★/5★保底文本行被注释，实际“已垫抽数”主要通过列表头部的现有保底行展示。
- `CreateRarityListWithPoolSeparators` 当前为 6★/5★列表插入卡池分隔行，分隔行只显示 `GroupHeaderText` 和横线。
- `MatchGachaPool(record, pools)` 已可通过 `PoolName + GachaTs` 匹配运行时 `ArknightsGachaPool`，导出也已使用该派生结果生成 `GachaPoolId`。

## Data Model Additions (UI-only)

### `GachaLogItemEx`

新增运行时/展示字段：

```csharp
public string? GachaPoolId { get; set; }
public string? GroupHeaderRightText { get; set; }
```

用途：

- `GachaPoolId`：仅用于 Arknights 运行时限定池分组；由 `MatchGachaPool` 派生，不入库、不导出。
- `GroupHeaderRightText`：仅用于卡池分隔行右侧显示，例如限定寻访的 `42 抽`。

### `GachaTypeStats`

新增展示字段：

```csharp
public string? ArknightsFirstTenGuaranteeText { get; set; }
```

用途：

- 非空时在通用 `GachaStatsCard` 额外显示一行完整文案：
  - `5★首次十连保底：已使用`
  - `5★首次十连保底：未使用`
- 仅由 `ArknightsGachaService` 填充；其他游戏保持 `null`，XAML 通过现有 `WhiteSpaceStringToVisibilityConverter` 隐藏该行。

## Limited Pool Grouping Contract

限定寻访分组键为运行时派生值：

```text
GachaPoolId -> PoolName -> 未知限定池
```

建议实现为小型私有 helper，避免散落重复逻辑：

```csharp
private const string UnknownLimitedPoolKey = "未知限定池";
private const string UnknownPoolName = "未知卡池";

private static string GetLimitedPityGroupKey(GachaLogItemEx item)
{
    if (!string.IsNullOrWhiteSpace(item.GachaPoolId)) return item.GachaPoolId;
    if (!string.IsNullOrWhiteSpace(item.PoolName)) return item.PoolName;
    return UnknownLimitedPoolKey;
}
```

展示名仍优先使用 `PoolName`，没有池名时显示 `未知卡池`，避免把内部 key 文案强塞到 UI。

## Pity Calculation Design

### Non-limited Arknights types

`标准寻访`、`中坚寻访`、`特殊寻访` 保持当前按类型累计逻辑：

- 6★ `Pity` 按 `GachaType` 连续累计，遇到 `RankType == 6` 重置。
- 5★现有已垫抽数显示保留，不用首次十连状态替换。

### Limited type

只对 `ArknightsGachaType.LimitedHeadhunting` 特殊处理：

- 6★ `Pity` 按具体限定池分组独立累计，遇到 `RankType == 6` 重置。
- 5★ `Pity` 按具体限定池分组独立累计，遇到 `RankType == 5` 重置，保持当前“已垫抽数”展示语义。
- 顶部/列表头部 6★保底行使用最近具体限定池当前 6★垫抽。
- 顶部/列表头部 5★保底行使用最近具体限定池当前 5★垫抽。
- 6★平均抽数保持现有公式：

```csharp
stats.Average_5 = stats.Count_5 == 0 ? 0 : (double)(stats.Count - stats.Pity_5) / stats.Count_5;
```

注意：这里的 `stats.Pity_5` 已经是最近限定池当前 6★垫抽；不额外按每个限定池分别扣尾巴。

## First Ten Guarantee Design

所有明日方舟查询类型都计算最近具体卡池的首次十连状态。

### 最近具体卡池

在该 `GachaType` 的 `list` 中取最新记录 `list.Last()`，用它所属的具体池作为状态目标：

- 限定寻访：使用限定分组键 `GachaPoolId -> PoolName -> 未知限定池`。
- 标准/中坚/特殊：使用相同的“具体池”概念，但只用于首十状态，不改变它们的已垫抽数累计方式。

### 判断方式

对目标具体池内记录按现有升序顺序取前 10 抽：

```text
前 10 抽内存在 RankType >= 5 -> 已使用
否则 -> 未使用
```

输出完整文本：

```text
5★首次十连保底：已使用
5★首次十连保底：未使用
```

不新增 `未知` 状态。

## Pool Separator Design

### Data

创建限定池分隔行前，先按具体限定池分组统计总抽数：

```text
limitedPoolTotalCounts[groupKey] = 该 UID 下该具体限定池全部记录数
```

6★列表和 5★列表使用同一份计数字典。

### UI fields

`CreateRarityListWithPoolSeparators` 扩展为可接收右侧文本解析逻辑，或保留方法名并增加参数：

```csharp
private static List<GachaLogItemEx> CreateRarityListWithPoolSeparators(
    List<GachaLogItemEx> items,
    int rankType,
    int displayGachaType,
    IReadOnlyDictionary<string, int>? limitedPoolTotalCounts = null)
```

当 `displayGachaType == ArknightsGachaType.LimitedHeadhunting` 且存在计数时，分隔行设置：

```csharp
GroupHeaderRightText = $"{totalCount} 抽";
```

其他类型不设置该字段。

### XAML

分隔行从当前：

```text
[卡池名] [横线]
```

扩展为：

```text
[卡池名] [横线] [N 抽]
```

建议布局：

```xml
<Grid.ColumnDefinitions>
    <ColumnDefinition Width="Auto" MaxWidth="160" />
    <ColumnDefinition />
    <ColumnDefinition Width="Auto" />
</Grid.ColumnDefinitions>
```

右侧文本：

- `Grid.Column="2"`
- `FontSize="12"`
- `Foreground="{ThemeResource TextFillColorTertiaryBrush}"`
- `Visibility` 绑定 `GroupHeaderRightText`，使用 `WhiteSpaceStringToVisibilityConverter`。

同样修改 6★列表和 5★列表两个分隔行模板，保持一致。

## Compatibility Notes

- 新增字段都在 UI projection 类型上，不改变 SQLite 表、记录模型或导出模型。
- `GachaPoolId` 是派生值；若池缓存缺失或无法唯一匹配，限定分组会退回 `PoolName`，再退回“未知限定池”。
- Unknown/unclassified records 仍不参与四个查询类型的统计卡，因为 `QueryGachaTypes` 不包含 `UnknownHeadhunting`。
- 分隔行是 UI-only 数据，不参与统计数量、平均值、导出或数据库写入。

## Edge Cases

- 无记录：不创建统计卡，无首十状态。
- 单池无 5★/6★：首十状态显示未使用，现有已垫抽数继续显示。
- 记录不足 10 抽且无 5★/6★：显示未使用。
- 记录超过 10 抽但前 10 抽无 5★/6★：仍按当前数据库记录显示未使用，不凭游戏规则推断。
- 限定记录缺少 `PoolName` 且无法匹配池：归入同一个未知限定池计算。
- 两个限定池同名但不同 `GachaPoolId`：匹配成功时按 `GachaPoolId` 区分；匹配失败时退回同名 `PoolName`，可能合并，这是已确认兜底策略。

## Validation Strategy

- Build: `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore`。
- Static diff hygiene: `git diff --check`。
- Manual UI checks with existing/generated Arknights data：
  - 限定池 A/B 分别计算 6★/5★已垫抽数。
  - 限定分隔行右侧显示同一池总抽数。
  - 标准/中坚/特殊不显示分隔行右侧抽数。
  - 所有明日方舟卡片显示首次十连状态行。
  - 导出文件字段不变。
