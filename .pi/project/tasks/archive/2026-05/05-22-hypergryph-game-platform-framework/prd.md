# 鹰角游戏专用平台框架

## Goal

为鹰角游戏建立独立于 HoYoPlay 的专用平台框架，用于复用多款鹰角游戏的身份、能力、官方 launcher contract 与本地运行信息。第一阶段只落地平台骨架和当前已经验证的能力，不实现未验证功能。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Follow-up source: `05-21-arknights-in-game-announcement-window` grill session
- Priority: P2

## Problem Statement

Starward 已经开始支持 Hypergryph/Arknights，但当前鹰角相关逻辑分散在多个位置：

- `HypergryphGameId` 同时承担游戏身份、launcher 请求参数、能力判断等职责。
- `GameLauncherService` 通过静态方法和局部 switch 判断鹰角能力。
- `HypergryphLauncherContentService` 只对 `arknights_cn` 做局部支持判断。
- 安装、更新、RPC 路径中直接依赖 `HypergryphGameId.FromGameBiz(...)`。
- `GameBiz` 已预留 Arknights / Endfield 多渠道，但当前只有 `arknights_cn` 的部分能力经过验证。

由于后续不止一款鹰角游戏，需要一个鹰角专用的 provider-style 框架来承载：

- Starward 已知的鹰角游戏列表；
- 官方 launcher/API 请求身份；
- 本地运行身份；
- 已验证能力 capability；
- 未验证能力的明确关闭状态。

此框架必须保持 contract-first，不把未知/未验证能力配置成可用。

## Confirmed Decisions

1. 第一阶段只做平台骨架 + 当前已验证能力接入。
2. 做鹰角专用框架，不做通用 `IGamePlatformProvider`，不重构 HoYoPlay。
3. 新增：
   - `HypergryphGameDescriptor`
   - `HypergryphGameCapability`
   - `HypergryphGameCapabilityKind`
   - `HypergryphGameRegistry`
   - `HypergryphLauncherIdentity`
   - `HypergryphLocalGameIdentity`
4. `HypergryphGameRegistry` 使用代码内静态 contract，不使用本地 JSON 或远程配置。
5. Capability 使用显式 bool record + `CapabilityKind` 查询方法，不使用 flags enum 作为主要存储。
6. Registry 登记所有 Starward 已知鹰角游戏：
   - `arknights_cn`
   - `arknights_global`
   - `arknights_bilibili`
   - `endfield_cn`
   - `endfield_global`
   - `endfield_bilibili`
7. 未验证游戏可以 known，但 `LauncherIdentity = null`，capability 默认全部 false。
8. 包体能力拆成：
   - `PackageMetadata`：读取官方包体元数据，用于版本/大小/包列表展示。
   - `PackageInstall`：基于官方包体元数据执行安装/更新任务。
9. `HypergryphGameDescriptor` 增加可选 `HypergryphLocalGameIdentity`，只记录已验证的 exe/config 等本地运行信息。
10. 第一阶段采用兼容迁移：关键能力判断切到 `HypergryphGameRegistry`，但 `HypergryphGameId` 和现有执行路径暂时保留。
11. 参考 HoYoPlay 现有身份模型，第一阶段不新增 `GameKey` / `ProductKey`；产品族信息使用 `GameBiz.Game`，避免 YAGNI 和命名混淆。
12. 能从 HoYoPlay 复用或学习的边界尽量复用：身份分层、服务缓存、共享包体模型、RPC 任务模型、执行前重取 metadata、能力 gating 和 HoYoPlay-only null 边界。
13. Registry 实现跟随 HoYoPlay/Starward 现有静态映射风格：每个 known game 使用独立静态 descriptor，通过 `GameBiz` switch 返回；不使用 dictionary，不公开 `All`，unknown 返回 `null`。
14. 第一阶段不对 `HypergryphGameId` 加 `[Obsolete]`；它是兼容 adapter，但新 gating 代码使用 registry。
15. 第一阶段不新增 Hypergryph package metadata 缓存，不新增完整 `HypergryphService`。
16. `AnnouncementWindow` / `AnnouncementRedDot` 只保留 false capability，不接入 UI 或 `GameFeatureConfig`。
17. `HypergryphGameRegistry` 不影响 `GameFeatureConfig` 页面支持，也不修改 `GameBiz.IsKnown()`。

## Requirements

### Registry / Descriptor

- 新增鹰角专用 registry，不与 HoYoPlay `GameId` / `LauncherId` 混用。
- Registry 必须是代码内静态 contract。
- Registry 实现使用独立静态 descriptor + `GameBiz` switch，保持与 `GameId.FromGameBiz(...)`、`LauncherId.FromGameBiz(...)`、`GameFeatureConfig.FromGameBiz(...)` 相近的静态映射风格。
- Registry 第一阶段不公开 `All` / `AllGameBizs`；当前调用方只按 `GameBiz` 查询。
- Unknown `GameBiz` 返回 `null`；known-but-unverified 游戏返回 descriptor 但 capability 全 false。
- Registry 必须能区分：
  - 已知鹰角游戏；
  - 是否有官方 launcher/API identity；
  - 每个能力是否已验证。
- 每个 capability 为 `true` 时必须可追溯到现有 spec 或 research/task 证据。
- 未验证游戏不得因为 known 而自动获得任何网络、安装、修复、预下载、公告窗口能力。

### Capability

- 使用显式 bool 字段建模能力。
- 至少包含：
  - `PackageMetadata`
  - `PackageInstall`
  - `LauncherFeed`
  - `Repair`
  - `Predownload`
  - `AnnouncementWindow`
  - `AnnouncementRedDot`
- 提供 `Has(HypergryphGameCapabilityKind kind)` 或 registry-level `HasCapability(...)` 查询。
- `Capability.Has(...)` 表示 descriptor 内声明的原始 bool；`HypergryphGameRegistry.HasCapability(...)` 表示可对外使用的有效能力，必须同时满足 capability 为 true 且该能力所需 identity 存在。
- 第一阶段所有网络/安装/公告类能力都需要 `LauncherIdentity` 存在；未验证游戏即使 known 也不得返回有效能力 true。
- `PackageInstall` 的有效能力必须同时满足 `PackageInstall = true`、`PackageMetadata = true` 且 `LauncherIdentity` 存在；能安装必须先能读取官方包体 metadata。
- `PackageMetadata` 与 `PackageInstall` 必须分开，避免展示元数据和执行安装的风险边界混淆。

### Identity

- `HypergryphGameDescriptor` 不新增 `GameKey` / `ProductKey` 字段；产品族使用现有 `GameBiz.Game` 表达，例如 `arknights_cn -> arknights`、`endfield_cn -> endfield`。
- `HypergryphLauncherIdentity` 表达官方 launcher/API 请求身份：
  - `AppCode`
  - `Channel`
  - `SubChannel`
  - `LauncherAppCode`
  - `LauncherSubChannel`
- `HypergryphLocalGameIdentity` 表达已验证本地运行信息：
  - `ExecutableName`
  - `DefaultInstallFolderName`
- 本地版本文件继续沿用 Starward/HoYoPlay 现有 `config.ini` 约定，不在第一阶段额外建模 `ConfigFileName`。
- `DefaultInstallFolderName` 第一阶段只记录已验证 metadata，不接入 `InstallGameDialog` 默认安装路径生成；默认安装路径继续沿用 Starward 当前 `Path.Combine(baseFolder, GameBiz)` 行为。
- 未验证游戏允许没有 `LauncherIdentity` 和 `LocalIdentity`。

### HoYoPlay Reuse / Learning Constraints

- 复用 HoYoPlay 的身份分层思想：
  - `GameBiz` 是 Starward 持久化业务身份；
  - HoYoPlay 的 `GameId.Id` 对应官方游戏 ID；
  - HoYoPlay 的 `LauncherId` 对应 launcher/API 入口身份；
  - Hypergryph 对应拆成 `GameBiz` + `HypergryphLauncherIdentity`，不额外引入暂时无用途的 product key。
- 复用 Starward 现有共享模型边界：Hypergryph 包体最终仍转换成 HoYoPlay-compatible 的 `GamePackage` / `GamePackageFile` / `GameId` 临时任务模型，以复用安装/RPC 管线。
- 学习 HoYoPlayService 的缓存策略：展示类 metadata 可以短缓存，执行路径不得只用缓存；安装/更新前继续由 RPC/执行路径重新获取官方 metadata。
- 学习 HoYoPlay 的 local config 边界：本地 exe / install folder 类信息需要来源明确；Hypergryph 没有 HoYoPlay `GameConfig` 接口时，只能把已验证值写入 `LocalIdentity`，未验证游戏不猜。
- 学习现有 capability gate：UI、service、RPC 三层都必须先判断 capability，再调用对应 provider API。
- 不复用 HoYoPlay `LauncherId`、`GameId.FromGameBiz(...)` 非空映射、公告窗口/红点、repair、predownload 语义来表达 Hypergryph 能力。
- `GameFeatureConfig` 继续负责页面/导航支持；`HypergryphGameRegistry` 只负责 provider identity/capability。
- `GameBiz.IsKnown()` 继续作为全局已知业务身份来源，不依赖 Hypergryph registry。

### Compatibility

- `HypergryphGameId` 暂时保留，作为兼容过渡层，第一阶段不加 `[Obsolete]`，避免对当前执行路径制造 warning。
- `HypergryphGameId.FromGameBiz(...)` 应从 registry 读取有 `LauncherIdentity` 的 descriptor 后构造旧模型。
- 旧属性语义映射：
  - `HasVerifiedPackageViewContract` -> `Capability.PackageMetadata`
  - `HasVerifiedPackageContract` -> `Capability.PackageInstall`
  - `HasVerifiedRepairContract` -> `Capability.Repair`
  - `HasVerifiedPredownloadContract` -> `Capability.Predownload`
- 第一阶段不要求把 `HypergryphClient` / RPC / install execution 签名全部改成 descriptor。

### Integration Points

第一阶段至少应把这些 gating 入口切到 registry：

- `HypergryphGameId.IsKnownGameBiz(...)`
- `GameLauncherService.IsHypergryphGame(...)`
- `GameLauncherService.CanCheckGamePackage(...)`
- `GameLauncherService.CanInstallGamePackage(...)`
- `GameLauncherService.CanRepairGame(...)`
- `GameLauncherService.CanPreDownloadGame(...)`
- `GameLauncherService.GetLatestGameVersionAsync(GameBiz)` 的鹰角 metadata 调用前判断
- `GameLauncherService.GetGameExeName(...)` 的鹰角分支
- `HypergryphLauncherContentService.GetLauncherContentAsync(...)` 的支持判断

### Current Verified Values

`arknights_cn` 当前已验证：

- 产品族由 `GameBiz.arknights_cn.Game` 表达为 `"arknights"`，不单独存储 `GameKey` / `ProductKey`。
- `LauncherIdentity`:
  - `AppCode = "GzD1CpaWgmSq1wew"`
  - `Channel = 1`
  - `SubChannel = 1`
  - `LauncherAppCode = "abYeZZ16BPluCFyT"`
  - `LauncherSubChannel = 1`
- `LocalIdentity`:
  - `ExecutableName = "Arknights.exe"`
  - `DefaultInstallFolderName = "arknights_cn"`
- Capability:
  - `PackageMetadata = true`
  - `PackageInstall = true`
  - `LauncherFeed = true`
  - `Repair = false`
  - `Predownload = false`
  - `AnnouncementWindow = false`
  - `AnnouncementRedDot = false`

其他已知鹰角游戏第一阶段：

- `LauncherIdentity = null`
- `LocalIdentity = null`
- 所有 capability 为 false

## Out of Scope

- 不实现新公告窗口、公告红点、repair、predownload、account center、battle record、daily note、self query、cloud game。
- 不验证 Endfield / 国际服 / B服新官方 contract。
- 不引入远程配置、本地 JSON 配置或用户可切换 capability。
- 不把 HoYoPlay 抽象进通用 provider，不重构 HoYoPlay 现有服务。
- 不改变 HoYoPlay 游戏现有公告、红点、安装、修复、预下载行为。
- 不开启 `GameFeatureConfig.InGameNoticesWindow` 来表达任何鹰角能力。
- 不让 Hypergryph registry 接管页面导航或全局 `GameBiz.IsKnown()`。
- 不新增 package metadata cache 或完整 `HypergryphService`。

## Remaining Grill Defaults

2026-05-21 后续 grill 授权：剩余未逐项询问的设计细节默认采用浮浮酱推荐方案。执行规则为：先对照 HoYoPlay/Starward 现有结构；若存在 provider-neutral 可复用模式则以现有结构为准；若没有现成结构，则采用最小、contract-first、不过度设计的推荐方案。

## Acceptance Criteria

- [ ] 新增鹰角专用 Descriptor / Capability / Registry / Identity 模型。
- [ ] Registry 登记全部 Starward 已知鹰角游戏，但只有 `arknights_cn` 当前验证能力为 true。
- [ ] `arknights_cn` 的 package metadata / package install / launcher feed 能力来自 registry。
- [ ] 未验证鹰角游戏不会调用 Hypergryph package/feed/repair/predownload 接口。
- [ ] `HypergryphGameId` 兼容保留，并从 registry 构造，不再自带分散能力 truth source。
- [ ] `GameLauncherService` 的鹰角能力 gating 入口改为查询 registry。
- [ ] `HypergryphLauncherContentService` 通过 registry/capability 判断 feed 支持，保持只支持 `arknights_cn`。
- [ ] `GameLauncherService.GetGameExeName(GameBiz)` 对鹰角游戏从 registry 的 `LocalIdentity` 获取 exe，未验证游戏不猜 exe。
- [ ] `GameId.FromGameBiz(...)` 和 `LauncherId.FromGameBiz(...)` 对鹰角游戏继续返回 `null`。
- [ ] `arknights_cn` 现有包体展示、安装/更新、launcher feed 行为不变。
- [ ] HoYoPlay 游戏现有行为不变。
- [ ] 代码中没有通过 JSON/远程配置动态开启 capability。
- [ ] 构建验证通过。
