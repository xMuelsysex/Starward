# 补全明日方舟与米哈游游戏差异清单

## Goal

梳理 Starward 中明日方舟 / Hypergryph 游戏与米哈游 / HoYoPlay 游戏之间的功能差异、平台边界和后续适配优先级，避免把 HoYoPlay 专有能力误套到 Hypergryph 游戏上，同时为后续实现（例如公告/资讯）提供清晰范围。

## User Value

- 用户能清楚看到明日方舟当前支持、暂不支持、可研究支持的能力。
- 开发时能按平台能力矩阵做 capability gate，而不是在页面里散落临时判断。
- 后续补齐公告、资讯、包体、登录、战绩、截图等能力时，有统一的优先级和安全边界。

## Current Status Update - 2026-05-20

- 本规划/矩阵任务已完成，状态更新为 `completed`。
- P1 后续任务 `05-20-arknights-hypergryph-launcher-feed` 已完成、提交、推送并归档。
- P1 实现提交：`60f973d feat: add Hypergryph launcher feed`。
- 当前 `arknights_cn` 启动器页已通过 Hypergryph 官方公开 `batch_proxy` 内容接口展示 banner/feed，并支持 announcement 为空时的 banner-only 展示。
- P1 未引入 HoYoPlay `GameId` / `LauncherId` 映射，未开启 HoYo 游戏内公告窗口、红点、战绩 UID 查询，也未请求或保存 token/Cookie/device secret。
- 后续尚未执行的候选任务仍为 P2/P3：截图管理基础支持、Arknights 设置 contract 研究、Account Center 角色/UID 发现研究、repair/predownload 研究，以及 global/Bilibili/Endfield 独立 contract 研究。

## Confirmed Facts From Repository

### Current Arknights capability state

- `GameFeatureConfig.arknights_cn` 当前开放页面：
  - `GameLauncherPage`
  - `GameSettingPage`
  - `GachaLogPage`
- 米哈游游戏普遍还开放：
  - `ScreenshotPage`
  - `GameRecordPage`
  - `SelfQueryPage`
  - 部分游戏开放 `GenshinBeyondGachaPage`
- `arknights_cn` 当前未开启：
  - `InGameNoticesWindow`
  - `SupportHardLink`
  - `SupportCloudGame`
  - `SupportGameAccountSwitcher`
  - `SupportDailyNote`

### Announcement / notice difference

- 米哈游游戏使用 `GameNoticeClient` 生成 SDK 公告 Web URL，并调用 `getAlertAnn` 类接口判断红点。
- `GameNoticeService` 依赖米哈游战绩 UID 或注册表里的最近 UID。
- `GameBannerAndPost` 当前通过 `CurrentGameId` 调用 `HoYoPlayService.GetGameContentAsync` 获取轮播图/资讯，并通过 `GameFeatureConfig.InGameNoticesWindow` 控制游戏公告按钮。
- 明日方舟没有 HoYoPlay `GameId`，不能直接复用当前 HoYoPlay banner/post 和公告红点路径。
- 历史研究已验证 Hypergryph 官方启动器内容接口：`https://launcher.hypergryph.com/api/proxy/web/batch_proxy`，可请求 `get_main_bg_image`、`get_banner`、`get_announcement` 等内容。
- 之前平台化 PRD 明确把 news/announcement feed 排除在第一阶段之外，但用户现在提出要继续补全“比如公告”这类差异。

### Launcher/package difference

- 当前代码已有 Hypergryph 专用身份模型 `HypergryphGameId`，与 HoYoPlay `GameId` 分离。
- `GameLauncherService` 当前将 HoYoPlay 和 Hypergryph 能力分开判断：
  - `CanCheckGamePackage`
  - `CanInstallGamePackage`
  - `CanRepairGame`
  - `CanPreDownloadGame`
  - `CanDirectLaunchGame`
- `arknights_cn` 已有 verified package/install/package view contract。
- Hypergryph repair 和 predownload contract 当前仍为 false。
- `HypergryphClient.GetLatestGameAsync` 使用官方 `launcher.hypergryph.com/api/game/get_latest` 获取明日方舟 PC 包体元数据。

### Gacha difference

- 明日方舟寻访记录已走独立 `ArknightsGachaService` / Account Center WebView 或手动 token 输入路径。
- 现有研究确认明日方舟寻访记录不是 HoYo 游戏本地 WebCache authkey 模式。
- 安全边界：不注入进程、不 MITM、不保存/打印敏感 token。

### Settings / registry difference

- `GameFeatureConfig.arknights_cn` 当前开放 `GameSettingPage`。
- `GameSettingPage` 对明日方舟显示 Arknights 图标，但 `IsResolutionSettingEnable` 只对 `bh3` / `hk4e` / `hkrpg` / `nap` 开启，不对 `arknights` 开启。
- 明日方舟当前可用设置主要是 Starward 自有启动参数/弹窗窗口等基础设置。
- `GameSettingService` 读写的是米哈游/HoYo Unity 注册表键；`GameBiz.GetGameRegistryKey()` 对未匹配游戏会回退到 `HKEY_CURRENT_USER`，因此不能把现有分辨率/语言写入逻辑直接套到 Arknights。
- 历史研究已指出 Arknights 注册表 key / 配置文件路径未验证，需要真实 Windows 安装样本确认后才能启用写入。

### Game record / daily note / SelfQuery difference

- `GameRecordPage` 使用 `GameRecordService`，背后是 `HyperionClient` / `HoyolabClient`，面向米游社/HoYoLAB Cookie、角色和战绩 API。
- `DailyNoteButton` 只对 `bh3` / `hk4e` / `hkrpg` / `nap` 分支加载实时便笺模型。
- `SelfQueryPage` 只对 `hk4e` / `hkrpg` / `nap` 显示查询列表并读取对应 self-query 数据。
- `arknights_cn` 当前未开放 `GameRecordPage`、`SelfQueryPage`、`SupportDailyNote`。
- 仓库内没有 Hypergryph/Arknights 战绩、实时便笺或自助查询官方 contract；这些能力不能复用米游社/HoYoLAB Cookie、DS、device_fp、角色模型。

### Known historical planning

- `.pi/project/tasks/archive/2026-05/05-13-hypergryph-platformization-prd/prd.md` 曾定义 Hypergryph 平台化边界，第一阶段排除公告/news feed。
- `.pi/project/tasks/archive/2026-05/05-07-hypergryph-arknights-download/research/hypergryph-launcher-assets-api.md` 已记录 Hypergryph 官方启动器内容接口和 `get_announcement` 存在。
- `.pi/project/tasks/archive/2026-05/05-03-adapt-arknights-game-frameworks/research/arknights-gacha-settings.md` 已记录不要把 HoYo package/check/repair/predownload/game notices/login-auth-ticket 流程直接套到 Arknights。

## Requirements Draft

- 本任务产出限定为“差异清单/能力矩阵 + 后续任务拆分”，不直接实现公告、资讯或红点。
- 建立明日方舟/Hypergryph 与米哈游/HoYoPlay 的功能差异清单。
- 每一项差异至少标明：
  - 当前 Starward 状态；
  - HoYoPlay 现有实现入口；
  - Hypergryph/Arknights 是否已有官方或本地证据；
  - 是否可复用现有 UI/服务；
  - 是否需要独立 provider/client；
  - 安全/隐私边界；
  - 推荐优先级。
- 至少覆盖以下差异域：
  - 启动器轮播/资讯/公告与红点；
  - 安装、更新、修复、预下载、包体查看；
  - 登录/账号切换/auth ticket；
  - 抽卡/寻访记录同步；
  - 战绩、实时便笺、SelfQuery；
  - 游戏设置与注册表/配置文件；
  - 截图目录、截图管理、游戏内截图兼容；
  - 云游戏、硬链接、渠道服支持；
  - 本地 UID/角色发现；
  - 图标、背景、缩略图、启动器视觉资源；
  - 日志、缓存、官方启动器本地文件可用性。
- 对“公告”单独给出适配方案选项：
  - 继续隐藏；
  - 只显示 Hypergryph launcher news/announcement feed；
  - 做类似米哈游的独立游戏公告窗口；
  - 做红点提醒（仅在官方接口可稳定证明时）。
- 不把 HoYoPlay `GameId` / `LauncherId` / 公告 URL / 战绩 UID 逻辑复用到 Hypergryph 游戏。
- 不实现需要账号 token、Cookie、设备 secret、私有签名或逆向绕过的能力。

## Acceptance Criteria Draft

- [ ] PRD 或设计文档中有完整能力矩阵，覆盖上面列出的差异域。
- [ ] 每个差异域都有当前代码证据或明确“未验证/需要样本”的标记。
- [ ] 公告/资讯差异有明确推荐策略和后续实现拆分建议。
- [ ] 明确哪些能力可直接复用现有 Starward UI，哪些必须新增 Hypergryph provider/service。
- [ ] 明确不会误用 HoYoPlay 路径的 capability gates。
- [ ] 明确后续 MVP 的范围和不做项。
- [ ] 能力矩阵包含用户可见状态/文案策略，避免隐藏、灰显、空页面和 HoYo 风格错误提示混用。

## Out of Scope Draft

- 本规划阶段不直接实现公告、资讯或红点。
- 不做 Hypergryph 官方启动器 Web UI 嵌入。
- 不做账号 token、Cookie、设备 secret、私有签名、TLS 绕过或进程注入。
- 不支持尚未验证官方 contract 的全球服、B 服或 Endfield 包体管理。
- 不把明日方舟伪装成 HoYoPlay 游戏。

## Decisions

- 本任务最终产出是“差异清单/能力矩阵 + 后续任务拆分”。
- 本任务不直接包含第一项实现（例如公告/资讯），后续实现应从矩阵中拆独立任务。
- 能力矩阵主轴以当前可落地的 `arknights_cn` 为对象。
- `arknights_global`、`arknights_bilibili`、`endfield_cn`、`endfield_global`、`endfield_bilibili` 作为未验证/未来占位对象记录，不把它们的能力默认等同于 `arknights_cn`。
- 后续任务拆分中将“明日方舟启动器公告/资讯 feed”作为第一优先级；先做官方 feed 展示，不把红点提醒纳入第一实现。
- 账号/登录相关能力拆为低优先级安全研究任务：只研究 Hypergryph Account Center 官方 WebView 登录后的角色/UID 发现；不研究游戏登录授权、账号切换、自动登录，不保存账号 token、role token、Cookie、设备 secret 或私有签名材料。
- 截图/截图管理列为公告/资讯之后的 P2 高优先级候选；先复用现有截图 UI 支持 Starward 截图目录和用户外部目录，明日方舟游戏内截图目录必须先获得真实安装样本或官方/本地文件证据。
- 游戏设置/注册表能力列为 P2/P3 研究任务，但优先级低于公告/资讯和截图；能力矩阵必须明确当前仅基础启动设置可用，分辨率/全屏/语言等游戏内设置写入必须先复核 Arknights Windows 注册表/配置 contract，禁止使用 `HKEY_CURRENT_USER` 回退路径写入。
- 战绩、实时便笺、SelfQuery 暂不拆独立后续任务；能力矩阵中标为低优先级研究候选，且依赖 Hypergryph 账号/角色/UID 官方 contract 研究结果。
- 公告/资讯 P1 后续任务范围限定为“启动器 feed + 外部链接打开”；允许设计上保留未来独立 Hypergryph 公告窗口扩展点，但 P1 不实现独立窗口、红点、WebView 注入或未读状态。
- 本规划任务补充轻量 `implement.md`，仅作为后续任务队列、证据清单、禁止路径和文档验证清单，不包含产品代码实现步骤。

## Open Questions

- None. 主人已 review 并确认当前规划完成。

## Child Task Breakdown - 2026-05-21

剩余未消除的平台差异已拆成父任务子任务。父任务现在作为 tracking epic 保持 `planning`，不再标记为全部完成。

| Priority | Child task | 差异域 |
| --- | --- | --- |
| P1 done | `05-20-arknights-hypergryph-launcher-feed` | 启动器 banner/feed，已完成并归档。 |
| P2 | `05-21-arknights-in-game-announcement-window` | 独立 Hypergryph 游戏公告窗口。 |
| P3 | `05-21-arknights-announcement-red-dot-contract` | 公告红点/未读提醒 contract。 |
| P3 | `05-21-arknights-repair-contract` | 修复能力 contract。 |
| P3 | `05-21-arknights-predownload-contract` | 预下载/staged package contract。 |
| P3 | `05-21-arknights-account-login-boundaries` | 账号登录/账号切换/auth ticket 边界。 |
| P3 | `05-21-arknights-account-center-role-uid-research` | Account Center 角色/UID 发现。 |
| P3 | `05-21-arknights-battle-record-contract` | 战绩 contract。 |
| P3 | `05-21-arknights-daily-note-contract` | 实时便笺 contract。 |
| P3 | `05-21-arknights-self-query-contract` | SelfQuery contract。 |
| P2 | `05-21-arknights-screenshot-management-basic` | 截图管理基础支持。 |
| P2 | `05-21-arknights-settings-registry-contract` | Windows 设置/注册表 contract。 |
| P3 | `05-21-arknights-cloud-game-contract` | 云游戏 contract。 |
| P3 | `05-21-arknights-hardlink-support-research` | 硬链接安装风险研究。 |
| P3 | `05-21-hypergryph-non-cn-channel-contracts` | global/B 服/Endfield provider contract。 |
| P2 | `05-21-arknights-visual-assets-provider` | 公开视觉资源/background provider 对齐。 |
