# Starward Technical Key Points

## 读法

这篇是“技术要点清单”，用于快速复习实现 Starward 功能时必须先想清楚的点。详细历史看 [[../Project Timeline/Release and Feature Timeline]]，完整源码索引看 [[../Sources/Commit Index]] / [[../Sources/Task Index]]。

## 1. 项目结构与职责边界

### 关键项目

| 路径 | 职责 | 常见改动场景 |
| --- | --- | --- |
| `src/Starward` | WinUI app、页面、功能服务、配置、导航 | UI、页面状态、服务注册、设置、启动器交互 |
| `src/Starward.Core` | API client、provider 模型、JSON context、核心领域模型 | 外部接口、包体元数据、gacha/skland/hoyoplay/hypergryph 模型 |
| `src/Starward.RPC` | named-pipe gRPC sidecar，安装/卸载/包体任务 | 需要权限、长任务、安装/更新/卸载 |
| `src/Starward.ContractTests` | 跨层契约测试 | provider 能力矩阵、导航 gate、安全边界、源码形态检查 |
| `.pi/project/spec` | 可执行实现规格 | 外部 provider、数据库、UI、日志、安全边界 |
| `docs/knowledge` | 项目知识库 | 长期记忆、学习笔记、历史索引 |

### 分层原则

- UI 页只负责展示、交互、页面生命周期；业务规则优先在 feature service 或 Core client。
- Core client 负责 HTTP、签名、JSON 模型、API 错误归一；不要依赖 WinUI。
- Feature service 负责编排：登录流程、API 调用顺序、数据转换、统计摘要。
- 持久化只保存稳定领域数据；外部认证凭据只在内存/当前流程使用。

## 2. Game identity / provider identity

### 关键类型与文件

- `src/Starward.Core/GameBiz.cs`
- `src/Starward.Core/HoYoPlay/GameId.cs`
- `src/Starward.Core/HoYoPlay/LauncherId.cs`
- `src/Starward.Core/Hypergryph/HypergryphGameRegistry.cs`
- `src/Starward/Features/GameFeatureConfig.cs`

### 技术要点

- `GameBiz` 是跨功能、可持久化的游戏/服务器身份。
- HoYoPlay `GameId` / `LauncherId` 是 HoYoPlay provider 专用身份，不是所有游戏都有。
- Hypergryph / Arknights / Endfield 不能伪造成 HoYoPlay `GameId`。
- `GameBiz.IsKnown()` 代表兼容识别，不等于 selector 可见，也不等于支持某能力。
- `AllGameBizs` 是内置可选列表，不是所有兼容值全集。

### 常见坑

- 错误：`GameId.FromGameBiz(CurrentGameBiz)!` 用在 Hypergryph 页面。
- 正确：先判断 `GameId.FromGameBiz(...) is GameId gameId`，或使用 `CurrentGameBiz` + provider gate。
- 错误：隐藏一个服务器时删除常量/`IsKnown()` 分支。
- 正确：只从 selector / auto-search / page capability 中隐藏，保留兼容常量，除非明确做迁移。

## 3. Capability gate 技术要点

### 关键 gate

| Gate | 位置 | 控制什么 |
| --- | --- | --- |
| `GameFeatureConfig.SupportedPages` | `src/Starward/Features/GameFeatureConfig.cs` | 页面/导航能力 |
| `HypergryphGameRegistry.HasCapability(...)` | `src/Starward.Core/Hypergryph` | Hypergryph 包体、feed、背景、修复、预下载等能力 |
| `GameSelector.IsSelectableGameBiz(...)` | `GameSelector.xaml.cs` | 用户可见/可选服务器 |
| RPC task identity checks | `src/Starward.RPC` + contract tests | 安装/卸载/包体任务安全边界 |

### 技术要点

- “有官网/新闻/视频”不等于“可安装/可更新”。
- “CN 可用”不等于“B服/global 可用”。
- “有 package metadata”不等于“repair/predownload 也可用”。
- “页面隐藏”不等于“直接导航安全”；页面内部也要 guard。

### 新能力 checklist

1. 哪个 `GameBiz`？
2. 哪个 provider？HoYoPlay 还是 Hypergryph？
3. 证明的是哪个 capability？
4. 哪些相似 capability 明确不支持？
5. UI gate、service gate、Core/RPC gate 是否一致？
6. Contract test 是否覆盖支持和拒绝两边？

## 4. Game selector 技术要点

### 关键文件

- `src/Starward/Features/GameSelector/GameSelector.xaml.cs`
- `src/Starward/Features/GameSelector/GameBizIcon.cs`
- `src/Starward.Core/GameBiz.cs`

### 可见性来源

- `GameBiz.AllGameBizs`
- HoYoPlay `gameInfos` cache/API
- `AppConfig.SelectedGameBizs`
- `AppConfig.CurrentGameBiz`
- 默认 family entry（例如 Arknights/Endfield 主入口）
- server suffix loop：`_cn` / `_global` / `_bilibili`
- `HypergryphAutoSearchCandidates`

### 技术要点

- 隐藏服务器要防止从 pinned、last selected、suffix loop、auto-search 中“复活”。
- Hypergryph 游戏没有 HoYoPlay server icon 时，用 text badge（CN/GL/B）比伪造图标更稳。
- 自动搜索不应猜测未验证游戏路径；只使用已保存/已配置/已验证的路径来源。

## 5. WinUI / Navigation 技术要点

### 关键文件

- `src/Starward/Features/ViewHost/MainView.xaml`
- `src/Starward/Features/ViewHost/MainView.xaml.cs`
- `src/Starward/Frameworks/PageBase.cs`
- `src/Starward/Features/GameFeatureConfig.cs`

### 页面接入 checklist

1. XAML 新增 `NavigationViewItem`，默认 `Visibility="Collapsed"`。
2. `MainView.xaml.cs` 根据 `CurrentGameFeatureConfig.SupportedPages.Contains(...)` 控制可见性。
3. `ItemInvoked` / tag 映射到页面类型。
4. `NavigateTo(...)` 中央 gate 能拒绝 unsupported page。
5. 页面 `OnNavigatedTo` 再做本地 guard。
6. 页面 `OnUnloaded` 取消异步任务、清理瞬时状态。
7. Contract test 保护导航项默认隐藏、gate 和映射。

### 常见坑

- 只隐藏导航项但没有本地 page guard：messenger 或直接导航仍可能打开。
- 页面异步任务没有 cancellation：切页后仍更新 UI 或保留敏感凭据。
- `CurrentGameId` 对 Hypergryph 为 null：页面初始化不能硬依赖。

## 6. Hypergryph package / launcher 技术要点

### 关键文件

- `src/Starward.Core/Hypergryph/HypergryphClient.cs`
- `src/Starward.Core/Hypergryph/HypergryphGameRegistry.cs`
- `src/Starward/Features/GameLauncher/GameLauncherService.cs`
- `src/Starward/Features/GameInstall/**`
- `src/Starward.RPC/**`
- `.pi/project/spec/backend/external-package-providers.md`
- `.pi/project/spec/backend/hypergryph-launcher-content.md`

### 包体能力 checklist

- 官方 endpoint 是否返回 package URL？
- 是否有 size？
- 是否有 MD5/checksum？
- split archive / segments 是否完整？
- install/update/repair/predownload 分别是否有证据？
- RPC 是否在目录创建/下载前拒绝 unsupported identity？
- 日志是否避免 signed URL / token / header？

### 增量更新要点

- Update 时传本地 `config.ini` `game_version`。
- 有匹配且合法的 `patch.patches[]` 时用 patch。
- install 或无本地版本时用 full `pkg.packs[]`。
- patch metadata malformed 时失败，不静默回 full package 假装成功。

### 视觉资源要点

- `LauncherVisualAssets` 是 presentation capability，不是 package capability。
- 背景图下载必须验证 HTTP(S) URL + MD5。
- 缓存 ID / 文件名复用既有背景 pipeline，不新增第二套。

## 7. Gacha / 数据导入技术要点

### 关键文件

- `src/Starward.Core/Gacha/**`
- `src/Starward.Core/Gacha/Arknights/**`
- `src/Starward/Features/Gacha/**`
- `src/Starward/Features/Database/DatabaseService.cs`
- `.pi/project/spec/backend/arknights-gacha-account-center.md`

### 技术要点

- 抽卡记录是持久数据，凭据是瞬时输入。
- `GameBiz` 必须进入记录/导出/导入语义，否则多 provider 后会混淆。
- 导入源（小黑盒、官方 Account Center、Endfield API）需要 normalization，但不能丢失 pool/type 语义。
- pity / rule / classification 要独立记录，不要假设所有池共享规则。
- Schema/字段含义变化要同步 DB migration、模型、UI、导入导出、contract tests。

## 8. Skland / 森空岛技术要点

### 关键文件

- `src/Starward.Core/Skland/SklandClient.cs`
- `src/Starward.Core/Skland/SklandAuthModels.cs`
- `src/Starward.Core/Skland/SklandProfileModels.cs`
- `src/Starward/Features/Skland/SklandService.cs`
- `src/Starward/Features/Skland/SklandPage.xaml.cs`
- `.pi/project/spec/backend/skland-arknights-profile.md`

### 登录/接口链路

```text
gen_scan/login
-> scan_status
-> token_by_scan_code
-> oauth2/v2/grant
-> api/v1/user/auth/generate_cred_by_code
-> api/v1/game/player/binding
-> api/v1/game/player/info?uid={uid}
```

### 签名要点

- 使用 Android 空字段 profile：`platform=""`、`dId=""`、`vName=""`。
- `secret = path + queryOrBody + timestamp + headerJson`。
- `HMAC-SHA256(token, secret)` 后再 MD5 hex。
- GET query 必须和实际发送一致。
- 不添加 `web/v1` 静默 fallback。

### B服/官服绑定

- 官服：`channelMasterId == "1"`。
- B服：`channelMasterId == "2"`。
- `defaultUid` 只能在当前 channel 内优先。
- 不根据 `channelName` 文本判断。
- 不把 B服支持扩展成国际服支持。

### 敏感信息禁止项

- OAuth token
- Skland `cred`
- Skland credential `token`
- `sign`
- raw scan URL / scanId / scanCode
- Cookie
- real device ID / device secret

## 9. Hypergryph 游戏设置技术要点

### 关键文件

- `src/Starward/Features/GameSetting/GameSettingService.cs`
- `src/Starward/Features/GameSetting/GameSettingPage.xaml(.cs)`

### 技术要点

- 当前验证范围：`arknights_cn` / `endfield_cn` 官服。
- 设置来源：Unity PlayerPrefs-style Windows registry。
- 写 `common_setting_h2012961537` 这类 blob 时保留未知字段。
- Bilibili/global 不因相似注册表名自动启用。
- UI 控件 enable/visible 要跟 service 支持判断一致。

## 10. WebView2 / 公告技术要点

### 关键文件

- `src/Starward/Features/GameLauncher/ArknightsAnnouncementWindow.xaml(.cs)`
- `.pi/project/spec/backend/hypergryph-launcher-content.md`

### 技术要点

- WebView2 进程级 `WEBVIEW2_USER_DATA_FOLDER` 会影响环境创建。
- 不要在同一 flow 混用默认 WebView2 和带不同 user data/options 的自定义 `CoreWebView2Environment`。
- Endfield 公告 bug 的根因是 environment conflict，不是 URL/auth。
- 诊断日志不得包含完整 token URL、Cookie、OAuth/U8 token。
- 页面右上角关闭可通过 host message/点击区域映射实现，不一定要新增外部按钮。

## 11. 数据库 / 持久化技术要点

### 关键文件

- `src/Starward/Features/Database/DatabaseService.cs`
- `src/Starward/AppConfig.*.cs`
- `.pi/project/spec/backend/database.md`
- `.pi/project/spec/guides/db-schema-change-guide.md`

### 技术要点

- DB schema 改动要更新 `PRAGMA USER_VERSION` migration。
- Dapper model、SQL、UI、导入导出要一起改。
- 字段语义变化要做 semantic checklist。
- AppConfig 路径/portable/removable 行为不要绕过现有配置入口。
- 多步骤写入考虑 transaction。

## 12. Contract tests 技术要点

### 常见断言类型

- 运行时反射检查能力矩阵。
- 读取源码字符串检查 gate 顺序/禁止调用。
- 模拟 Core client HTTP handler，确保 unsupported metadata 不发请求。
- RPC service 构造 forged context，验证拒绝时机。
- XAML 字符串检查默认隐藏/绑定行为。

### 改代码时怎么同步测试

- 改 capability：更新支持/不支持两边预期。
- 改导航：更新 MainView + local page guard 检查。
- 改 provider identity：更新 HoYoPlay isolation 检查。
- 改安全边界：加 forbidden string / logging search / source contract。
- 改接口 endpoint：更新 spec + contract test，不只改 client。

## 13. 常用验证命令

```powershell
dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore
```

```powershell
dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore
```

```powershell
git diff --check -- "<changed paths>"
```

敏感信息搜索：

```powershell
rg "cred|token|cookie|sign|scanCode|dId" "src/Starward" "src/Starward.Core"
rg "Log.*cred|Log.*token|Log.*sign|logger.*cred|logger.*token|logger.*sign" "src/Starward" "src/Starward.Core"
```

## 14. 实现前快速问题清单

- 这个改动的 source of truth 是哪个文件？
- 有没有已有 registry/config/capability gate？
- 这个能力支持哪些 `GameBiz`，明确不支持哪些？
- 是否会把 presentation 误升级成 package management？
- 是否会持久化敏感凭据？
- 是否需要 DB migration 或 semantic checklist？
- 是否有 direct navigation / messenger 绕过 UI 隐藏？
- contract test 是否能防止下次误改？
