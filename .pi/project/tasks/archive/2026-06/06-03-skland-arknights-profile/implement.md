# 森空岛明日方舟个人数据查询 - Implement Plan

## Review Gate

开始实现前必须由用户确认本规划。确认后再运行 `task.py start`，进入实现阶段。

## Implementation Strategy

结构性实现，不做热修：新增森空岛 API/Core 层、Starward 功能页和导航入口；凭据严格瞬时使用；先实现角色练度 MVP，不实现养成计算/签到/论坛等扩展。

## Ordered Checklist

### 0. Pre-Implementation Context

- [ ] 运行 Phase 2 前置上下文加载：`trellis-before-dev`。
- [ ] 读取相关规格：
  - `.pi/project/spec/backend/arknights-gacha-account-center.md`
  - `.pi/project/spec/backend/logging.md`
  - `.pi/project/spec/frontend/directory-structure.md`
  - `.pi/project/spec/frontend/components.md`
  - `.pi/project/spec/frontend/state-management.md`
  - `.pi/project/spec/frontend/css-design.md`
  - `.pi/project/spec/shared/code-quality.md`
- [ ] 复查现有文件：
  - `src/Starward/Features/GameFeatureConfig.cs`
  - `src/Starward/Features/ViewHost/MainView.xaml`
  - `src/Starward/Features/ViewHost/MainView.xaml.cs`
  - `src/Starward.ContractTests/Program.cs`
  - `src/Starward/AppConfig.ServiceProvider.cs`
  - `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs`
  - `src/Starward/Features/Gacha/ArknightsGachaCredentialWindow.xaml.cs`

### 1. API Contract Confirmation

- [x] 用脱敏抓包或最小实测确认扫码/OAuth 链路；已通过任务目录临时脚本 `python .pi/project/tasks/06-03-skland-arknights-profile/skland_probe.py` 确认：
  - `gen_scan/login`
  - `scan_status`
  - `token_by_scan_code`
  - `oauth2/v2/grant`
  - `generate_cred_by_code`
- [x] 明确 `generate_cred_by_code` 采用 `api/v1` 还是 `web/v1`；两者均可用，MVP 只实现 `api/v1/user/auth/generate_cred_by_code`。
- [x] 明确签名头字段和值：采用 Android 风格 UA，`platform/dId/vName` 为空，签名 header JSON compact 序列化；已确认可请求 `binding` 和 `player_info`。
- [x] 若请求必须依赖真实设备指纹/设备画像服务，停止实现并回到规划；当前实测不需要。

### 2. Core Models and Client

- [ ] 新增 `src/Starward.Core/Skland/`。
- [ ] 定义认证模型：扫码、OAuth grant、cred、binding 返回结构。
- [ ] 定义角色数据模型：`SklandPlayerInfo`、`SklandCharacter`、`SklandSkill`、`SklandEquip`、`SklandCharacterInfo`、`SklandEquipmentInfo` 等。
- [ ] 新增 `SklandJsonContext` source-generation context。
- [ ] 实现 `SklandClient`：
  - [ ] `CreateScanAsync`
  - [ ] `GetScanStatusAsync`
  - [ ] `GetTokenByScanCodeAsync`
  - [ ] `GetGrantCodeAsync`
  - [ ] `GenerateCredByCodeAsync`
  - [ ] `GetBindingAsync`
  - [ ] `GetPlayerInfoAsync`
- [ ] 实现签名 helper，保证 GET query 和 POST body 与实际发送内容一致。
- [ ] 错误处理：HTTP 错误/API code 错误抛出受控异常，不包含敏感值。

### 3. Feature Service and State

- [ ] 新增 `src/Starward/Features/Skland/SklandService.cs`。
- [ ] 注册 `SklandClient` / `SklandService` 到 `AppConfig.ServiceProvider.cs`。
- [ ] `SklandService` 负责：
  - [ ] 扫码登录编排；
  - [ ] 森空岛明日方舟绑定角色选择；
  - [ ] 拉取 player info；
  - [ ] 统计概览指标；
  - [ ] 角色筛选、排序或提供页面可消费的数据结构。
- [ ] 不把 `cred/token/sign` 写入 AppConfig、数据库或日志。
- [ ] 页面卸载/取消时通过 `CancellationToken` 停止轮询和请求。

### 4. UI Page

- [ ] 新增 `SklandPage.xaml` / `SklandPage.xaml.cs`，继承 `PageBase`。
- [ ] 页面本地 gate：仅 `GameBiz.arknights_cn` 支持；直接导航到不支持游戏时返回 `GameLauncherPage` 或显示 unsupported。
- [ ] 未登录状态：登录说明 + “扫码登录森空岛”。
- [ ] 登录状态：扫码弹窗或页面内二维码/提示、轮询状态、取消。
- [ ] 数据状态：账号概览卡、筛选栏、角色卡片网格、角色详情区/弹窗。
- [ ] 视觉：森空岛风格信息层级 + Starward 原生 XAML 资源；不复制森空岛专有资产。
- [ ] 响应：加载中、刷新中、失败、无绑定角色、空筛选结果。
- [ ] 交互：刷新、重新登录、搜索、职业筛选、稀有度筛选、排序、选中角色查看详情。

### 5. Navigation and Capability Gate

- [ ] `GameFeatureConfig.arknights_cn.SupportedPages` 加入 `nameof(SklandPage)`。
- [ ] `arknights_global`、`arknights_bilibili`、`endfield_*` 不加入 `SklandPage`。
- [ ] `MainView.xaml` 添加 `NavigationViewItem_Skland`，入口文案“森空岛”。
- [ ] `MainView.xaml.cs` 添加可见性和 tag -> page 映射。
- [ ] 更新 `Starward.ContractTests/Program.cs` 中 Hypergryph feature page 预期和主导航 gate 检查。

### 6. Sensitive Data Review

- [ ] 全局搜索确认没有落库/配置/日志：
  - `rg "cred|SklandToken|OAuth|scanCode|sign|dId|generate_cred|token_by_scan_code" src/Starward src/Starward.Core`
- [ ] 检查异常消息和日志只包含接口名、状态码、错误码、脱敏 UID。
- [ ] 检查截图/导出路径不包含敏感信息。

## Validation Commands

### Quick Compile / Contract Checks

```powershell
dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore
```

```powershell
dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore
```

> `dotnet build` 仅作为快速编译检查；若用户要求最终构建/打包，需要按项目规则运行 `build.ps1`，且确认其清理输出目录的副作用。

### Probe Script Syntax Check

```powershell
python -m py_compile ".pi/project/tasks/06-03-skland-arknights-profile/skland_probe.py"
```

### Targeted Searches

```powershell
rg "SklandPage|NavigationViewItem_Skland|nameof\(SklandPage\)" "src/Starward"
rg "cred|token_by_scan_code|generate_cred|scanCode|sign|dId" "src/Starward" "src/Starward.Core"
rg "Log.*cred|Log.*token|Log.*sign|logger.*cred|logger.*token|logger.*sign" "src/Starward" "src/Starward.Core"
```

## Manual Validation Points

- [ ] `arknights_cn` 左侧导航显示“森空岛”；`arknights_bilibili`、`arknights_global`、`endfield_*` 不显示。
- [ ] 点击“森空岛”不会进入启动页，也没有启动游戏主按钮。
- [ ] 未登录页面可以打开扫码流程，取消后状态恢复。
- [ ] 扫码超时不会继续轮询；页面卸载后不继续请求。
- [ ] 登录后能找到明日方舟绑定角色并拉取 `/game/player/info?uid=`。
- [ ] 账号概览显示昵称、UID、等级、更新时间和统计值。
- [ ] 角色卡片显示名称、星级、职业、精英化/等级、潜能、信赖、技能专精、模组。
- [ ] 搜索、职业筛选、星级筛选、排序工作。
- [ ] 角色详情展示所有技能和模组，不因空模组/空技能崩溃。
- [ ] 接口失败/登录失效显示受控错误，不显示 token/cred/sign。
- [ ] 应用日志不包含敏感凭据。

## Risky Files / Rollback Points

| File/Area | Risk | Rollback |
| --- | --- | --- |
| `GameFeatureConfig.cs` | 导航能力误开到其他游戏 | 移除 `SklandPage` 支持项 |
| `MainView.xaml(.cs)` | 主导航映射错误 | 移除 `NavigationViewItem_Skland` 和映射 |
| `AppConfig.ServiceProvider.cs` | 服务注册影响启动 | 移除 Skland 服务注册 |
| `Starward.Core/Skland` | 外部 API/签名错误 | 删除 Core Skland 文件 |
| `Features/Skland` | UI/状态异常 | 删除页面和服务 |
| `Starward.ContractTests/Program.cs` | 页面集合预期不一致 | 恢复 Hypergryph page set 预期 |

## Non-Goals During Implementation

- 不保存长期森空岛登录态。
- 不做自动签到。
- 不做养成计算。
- 不做森空岛论坛/动态/好友。
- 不实现设备指纹绕过。
- 不启用 B 服/国际服森空岛数据。
- 不复制森空岛 App 专有 UI 资产。
