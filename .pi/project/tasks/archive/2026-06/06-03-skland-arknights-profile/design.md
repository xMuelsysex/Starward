# 森空岛明日方舟个人数据查询 - Design

## Scope

本任务规划 Starward 中的“森空岛”独立页面，MVP 只面向 `GameBiz.arknights_cn` 查询明日方舟国服个人角色练度。功能入口与“抽卡记录 / 游戏设置 / 游戏截图”同级，不放在启动页顶部操作区，不显示“启动游戏”主操作。

MVP 不实现自动签到、论坛/动态、好友、基建详情、仓库、材料规划/养成计算、B 服/国际服或终末地森空岛数据。`/game/cultivate/*` 养成计算接口仅作为后续候选。

## Evidence Summary

### Existing Starward Contracts

- Starward 已有 Hypergryph/明日方舟能力：启动器内容、公告窗口、抽卡记录同步。
- 现有明日方舟抽卡同步通过 `ak.hypergryph.com` Account Center WebView 捕获 `x-account-token`、`x-role-token`、可选 Cookie；这些敏感凭据只能瞬时使用，不得持久化、日志、导出。
- `ArknightsGachaClient.GetRoleInfoAsync` 当前只读取 `/user/api/role/info` 的 UID、昵称、渠道 ID，不含角色练度。
- 主导航由 `Features/ViewHost/MainView.xaml(.cs)` 和 `GameFeatureConfig.SupportedPages` 控制；Hypergryph 游戏当前支持 `GameLauncherPage`、`GameSettingPage`、`ScreenshotPage`、`GachaLogPage`。

### External Reference Implementations

- `FrostN0v0/nonebot-plugin-skland` commit `9c38038fc45dac06205c792ff6b9adf6c61864bf`（MIT）使用：
  - API base: `https://zonai.skland.com/api/v1`
  - 角色卡片：`GET /game/player/info?uid={uid}`
  - 森空岛凭据：`cred` 请求头 + `cred.token` 用于签名
  - 签名：`path + query/body + timestamp + headerJson` -> HMAC-SHA256 -> MD5
  - 登录链路：扫码/Hypergryph token -> OAuth grant -> `api/v1/user/auth/generate_cred_by_code`
- `gxy12345/arknights-plugin` commit `28e35e0810bbbac8f7c36b1efe67a15972a095a5`（MIT）交叉验证同一角色详情接口，并补充：
  - `GET /game/cultivate/info`
  - `GET /game/cultivate/player?uid={uid}`
  - `GET /game/cultivate/character?characterId={characterId}`
  - 扫码/OAuth 链路中 `generate_cred_by_code` 使用 `web/v1/user/auth/generate_cred_by_code`

两份参考实现均只能作为接口形态和字段线索；Starward 启用前仍需要最小实测或脱敏抓包确认。

## Architecture and Boundaries

### Feature Ownership

建议新增功能文件夹：

```text
src/Starward.Core/Skland/
  SklandClient.cs
  SklandAuthModels.cs
  SklandProfileModels.cs
  SklandJsonContext.cs

src/Starward/Features/Skland/
  SklandPage.xaml
  SklandPage.xaml.cs
  SklandService.cs
  SklandLoginDialog.xaml
  SklandLoginDialog.xaml.cs
  SklandCharacterCard.xaml          # 可选，若 XAML 复杂再拆
  SklandCharacterDetailDialog.xaml  # 可选，或先用右侧详情区
```

Core 层只负责 HTTP/API 请求、签名、JSON 模型和错误归一；Feature 层负责扫码流程、页面状态、筛选排序、展示格式和用户反馈。

### Navigation

- 在 `GameFeatureConfig.arknights_cn.SupportedPages` 中加入 `SklandPage`。
- 初始只对 `GameBiz.arknights_cn` 启用；`arknights_bilibili`、`arknights_global` 不启用，除非后续有独立证据。
- 在 `MainView.xaml` 添加 `NavigationViewItem_Skland`，显示文案“森空岛”。
- 在 `MainView.xaml.cs`：
  - 根据 `SupportedPages.Contains(nameof(SklandPage))` 控制可见性；
  - `ItemInvoked` tag 映射到 `typeof(SklandPage)`；
  - `NavigateTo` 的现有中央 gate 继续保护不支持页面。
- Contract tests 需要更新 Hypergryph 页面集合预期，避免误判为 HoYo-only 页。

### Authentication Flow

目标采用扫码/OAuth，不以手动粘贴 `cred/token` 为主要流程。

```text
用户点击“登录森空岛”
  -> POST https://as.hypergryph.com/general/v1/gen_scan/login { appCode }
  -> UI 显示二维码/扫码提示
  -> 轮询 GET https://as.hypergryph.com/general/v1/scan_status?scanId=...
  -> POST https://as.hypergryph.com/user/auth/v1/token_by_scan_code { scanCode }
  -> POST https://as.hypergryph.com/user/oauth2/v2/grant { appCode, token, type }
  -> POST https://zonai.skland.com/{api|web}/v1/user/auth/generate_cred_by_code { code, kind: 1 }
  -> GET https://zonai.skland.com/api/v1/game/player/binding
  -> 选择/确认明日方舟国服 UID
  -> GET https://zonai.skland.com/api/v1/game/player/info?uid={uid}
  -> 页面展示角色练度
```

`generate_cred_by_code` 的 `api/v1` 与 `web/v1` 入口都经 2026-06-03 最小实测确认可用，并且都能生成可用于 `binding` 和 `player_info` 的 `cred/token`。MVP 实现推荐只采用 `api/v1/user/auth/generate_cred_by_code`，因为它与第一参考实现一致且属于 API base；不实现静默双路 fallback。

### Credential and Security Boundary

必须遵守现有明日方舟抽卡同步的安全边界：

- 不持久化 OAuth token、森空岛 `cred`、森空岛 `token`、请求 `sign`、Cookie、真实设备 ID、设备 secret。
- 不在日志、异常消息、数据库、配置、导出、截图中写入敏感值。
- 用户重新打开页面需要重新扫码，除非后续另行设计明确、可审查的短期会话缓存；MVP 不做长期登录态。
- 日志只记录非敏感上下文，例如 `GameBiz`、脱敏 UID、接口名、HTTP 状态、错误码、是否超时。
- 签名算法允许实现公开请求签名：`path + query/body + timestamp + headerJson` -> HMAC-SHA256 -> MD5。
- 不实现设备指纹绕过；不保存真实设备 secret；不伪造长期设备身份。
- `dId` MVP 采用空值；2026-06-03 最小实测确认空 `dId` 可请求 `binding` 和 `player_info`。若未来接口要求真实设备指纹或设备画像服务，停止实现并回到规划。

## API Contracts

### Skland Signed Request Headers

2026-06-03 最小实测确认的目标请求头：

| Header | Source | Notes |
| --- | --- | --- |
| `cred` | `generate_cred_by_code` response | 敏感，只瞬时使用 |
| `sign` | 签名算法生成 | 敏感，不记录 |
| `timestamp` | Unix seconds | 参与签名 |
| `platform` | 空字符串 | Android 空字段组合实测可用 |
| `dId` | 空字符串 | 不做真实设备绕过，实测可用 |
| `vName` | 空字符串 | Android 空字段组合实测可用 |
| `User-Agent` | `Skland/1.32.1 ... Okhttp/4.11.0` | 不含敏感信息 |

签名输入需要严格匹配实际请求：

- GET：query 字符串为 URL 上的原始 query，如 `uid=123`。
- POST：body 参与签名时必须使用发送出去的同一 JSON 形态，避免签名和 body 序列化不一致。
- Header JSON 顺序/空白由实测确认后固定，不能靠多个格式静默尝试。

### Binding API

`GET https://zonai.skland.com/api/v1/game/player/binding`

用途：从森空岛账号绑定列表中找到 `appCode == "arknights"` 的角色，取默认 UID、昵称、渠道信息。MVP 默认选择第一个/默认明日方舟国服角色；如果同账号存在多个明日方舟角色，UI 后续可增加角色选择。

### Player Info API

`GET https://zonai.skland.com/api/v1/game/player/info?uid={uid}`

MVP 使用字段：

| Response Area | Field | Starward Use |
| --- | --- | --- |
| `status` | `uid`, `name`, `level`, `avatar`, `registerTs` | 页面账号概览 |
| `chars[]` | `charId`, `skinId`, `level`, `evolvePhase`, `potentialRank`, `mainSkillLvl`, `skills[]`, `equip[]`, `favorPercent`, `defaultSkillId`, `defaultEquipId`, `gainTime` | 角色练度源数据 |
| `chars[].skills[]` | `id`, `specializeLevel` | 技能专精展示 |
| `chars[].equip[]` | `id`, `level`, `locked` | 模组等级/解锁展示 |
| `charInfoMap` | `id`, `name`, `rarity`, `profession`（参考实现使用） | 角色名称、星级、职业 |
| `equipmentInfoMap` | `id`, `name`, `typeIcon`, `shiningColor`（参考实现使用） | 模组名称/类型展示 |

字段模型应允许未知字段存在；对关键字段缺失要显示受控错误或跳过对应角色，不应因单个角色缺少可选字段导致整页崩溃。

## UI Design

### Page Layout

页面名称：**森空岛**。

视觉方向：**森空岛风格 + Starward 原生实现**。接近森空岛的信息层级和卡片感，但不复制森空岛 App 专有 UI 资产。

```text
┌─────────────────────────────────────────────┐
│ 森空岛                                      │
│ ┌ 账号概览卡 ─────────────────────────────┐ │
│ │ 头像  昵称 / UID / 等级 / 最后更新      │ │
│ │ 持有数 精二数 专三数 模组数 满信赖数    │ │
│ │                         [刷新] [重新登录]│ │
│ └─────────────────────────────────────────┘ │
│ [职业筛选] [星级筛选] [排序] [搜索]         │
│ ┌ 角色卡片网格 ──────────────────────────┐ │
│ │ 角色名 星级 职业                       │ │
│ │ 精英阶段 Lv / 潜能 / 信赖              │ │
│ │ 技能 Lv/M / 默认模组 Lv                │ │
│ └─────────────────────────────────────────┘ │
│ 选中角色 -> 右侧详情区或详情 Dialog         │
└─────────────────────────────────────────────┘
```

### MVP Display Fields

- 账号概览：昵称、UID（脱敏显示可选）、等级、最后更新时间、持有干员数、精二数、专三统计、已启用/已解锁模组数、满信赖数。
- 角色卡片：角色名、稀有度、职业、精英化阶段、等级、潜能、信赖、技能总等级、各技能专精摘要、默认模组及等级。
- 详情视图：角色基础信息、所有技能专精、所有模组状态、默认技能、默认模组。
- 筛选/排序：职业、稀有度、搜索、默认按精英化 -> 等级 -> 稀有度 -> 专精总和 -> 技能等级 -> 潜能 -> 信赖排序。

### Loading and Empty States

- 未登录：展示登录说明和“扫码登录森空岛”按钮。
- 等待扫码：展示二维码/扫码提示、倒计时、取消按钮。
- 加载中：显示进度状态，禁用重复刷新。
- 无绑定角色：提示森空岛账号没有明日方舟国服绑定角色。
- 接口失败：显示明确错误，如登录过期、签名失败、接口不可用、网络超时；不显示敏感头或 token。
- 不支持游戏：若被直接导航到非 `arknights_cn`，返回启动页或显示受控 unsupported 状态。

## Persistence and Caching

MVP 默认不新增数据库表，不持久化森空岛凭据。

允许的短期内存状态：

- 当前页面生命周期内的 `cred/token`；
- 当前页面生命周期内的角色数据；
- 当前页面状态的筛选/排序/搜索关键词。

允许的配置/持久化候选（MVP 可不做）：

- 最后使用的明日方舟 UID（仅 UID，参考抽卡同步安全边界）。

禁止持久化：

- OAuth token；
- 森空岛 `cred` / `token`；
- 请求签名；
- Cookie；
- 真实设备 ID / device secret。

## Failure Handling

| Condition | Behavior |
| --- | --- |
| 扫码超时/取消 | 停止轮询，清理瞬时 token，回到未登录状态 |
| OAuth grant 失败 | 显示登录失败，日志仅记录接口名/状态码/错误码 |
| `generate_cred_by_code` 失败 | 显示森空岛凭据获取失败；若 `api`/`web` 入口未确认，不静默双试 |
| binding 无明日方舟角色 | 显示无绑定角色，不请求 player info |
| player info 返回非 0 code | 显示接口错误 message/code，日志不含敏感值 |
| JSON 缺少关键字段 | 显示数据格式不兼容；记录缺失字段名 |
| 页面卸载时仍在请求 | 取消请求，清理瞬时凭据引用 |
| 接口要求真实设备指纹 | 停止实现，更新 PRD/设计后再继续 |

## Compatibility and Rollback

- 新页面只启用在 `arknights_cn`，不会影响其他游戏页面。
- 不改动现有抽卡记录同步的数据表和 token 捕获逻辑。
- 不新增 package/install/update 能力，不影响 Hypergryph 启动器内容或包管理契约。
- 回滚可删除 `Features/Skland`、`Core/Skland` 并从 `MainView`/`GameFeatureConfig` 移除 `SklandPage`。

## Open Verification Needed Before Implementation

已完成 2026-06-03 最小实测：

1. 扫码链路字段和返回结构可用。
2. `api/v1` 与 `web/v1` 的 `generate_cred_by_code` 均可用；MVP 选择 `api/v1` 单入口。
3. Android 空 `platform/dId/vName` 签名头可用，不依赖设备指纹绕过。
4. `/game/player/info?uid=` 返回字段包含 MVP 所需字段。
