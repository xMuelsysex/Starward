# Adapt Existing Game Frameworks for Arknights

## Goal

让明日方舟在 Starward 中不只停留在启动页，而是尽量复用其他游戏已有框架，逐步接入可用的工具页面。首要关注用户明确提到的“抽卡记录”和“设置更改”，同时保持没有 HoYoPlay `GameId` 的第三方游戏路径安全。

## What I Already Know

* 用户希望把其他游戏已有框架适配到明日方舟，包括抽卡记录、设置更改等。
* 明日方舟当前 `GameBiz` 为 `arknights_cn`，没有 HoYoPlay `GameId`。
* `GameFeatureConfig.FromGameBiz(GameBiz.arknights_cn)` 当前返回 `Default`，只包含 `GameLauncherPage`。
* 主导航是否显示设置页/抽卡页由 `GameFeatureConfig.SupportedPages` 决定。
* `GameSettingPage` 的基础设置 UI 已经较通用，但 `GameSettingService` 只实现了 BH3/Genshin/StarRail/ZZZ 的注册表读写。
* `GachaLogPage` 复用抽卡 UI，但底层需要每个游戏提供 `GachaLogClient`、`GachaLogService`、抽卡类型、数据库表和导入导出逻辑。
* 明日方舟素材/背景适配任务仍有未提交业务变更，后续实现需要避免混入无关 Trellis 初始化改动。

## Assumptions

* MVP 先接入“能可靠验证的功能”，不伪造不可用的官方接口。
* 如果明日方舟没有类似 HoYo 游戏的官方抽卡记录接口，抽卡页先实现本地记录/导入导出框架或明确降级提示，而不是提供会误导用户的同步按钮。
* 设置更改优先适配启动参数、分辨率、全屏/窗口模式等可从本机配置稳定读写的项。

## Requirements

* 明日方舟可以在导航中暴露已支持的页面，不支持的按钮/入口不得误导用户。
* 设置页支持明日方舟已验证的本地配置项；读取不到配置时保持现有“未安装/不可用”提示。
* 抽卡记录必须复用现有统计、删除、导入导出等 UI/服务边界；如果缺少官方同步能力，需要在 UI 和服务层有显式能力判断。
* 所有明日方舟特化逻辑以 `GameBiz` 为边界，不依赖 `CurrentGameId`。
* 数据库迁移、服务注册、导航能力、导入导出格式需要可测试、可回滚。

## Acceptance Criteria

* [ ] `GameFeatureConfig` 对 `arknights_cn` 只启用已经实现且可验证的页面。
* [ ] `GameSettingPage` 在 `CurrentGameBiz == arknights_cn` 且无 `CurrentGameId` 时可加载，不抛空引用异常。
* [ ] 明日方舟设置读写有单独服务逻辑或清晰分支，不影响 HoYo 游戏设置。
* [ ] 如实现抽卡记录，数据库表、类型枚举、服务注册、页面文本、统计逻辑均覆盖明日方舟。
* [ ] 如官方同步不可用，抽卡记录页隐藏/禁用同步入口并给出明确的能力降级，不影响现有三款 HoYo 抽卡记录。
* [ ] WSL 侧检查通过，并同步到 Windows 仓库后可从 Windows 路径执行可行的 build/check。

## Definition of Done

* 相关 specs 已阅读并在必要时更新。
* `implement.jsonl` 和 `check.jsonl` 指向 PRD、研究结果、相关 spec 与关键源码文件。
* 业务变更和 Trellis 工具初始化变更在状态报告中明确区分。
* 通过 `git diff --check`、JSONL 校验和可行的 .NET 构建验证。
* 不自动执行 `git commit` 或分支操作，除非主人明确要求。

## Out of Scope

* 不在本任务中逆向或绕过明日方舟/森空岛/鹰角的认证与风控。
* 不实现未经验证的生产 API 调用。
* 不重构整个抽卡系统为插件化架构，除非 MVP 必须。

## Technical Notes

* `src/Starward/Features/GameFeatureConfig.cs` 控制每个游戏可见页面。
* `src/Starward/Features/ViewHost/MainView.xaml.cs` 使用 `CurrentGameBiz` 与 `CurrentGameId` 决定导航参数。
* `src/Starward/Features/GameSetting/GameSettingPage.xaml.cs` 已使用 `CurrentGameBiz` 初始化设置，但依赖 `GameSettingService` 读取具体游戏配置。
* `src/Starward/Features/GameSetting/GameSettingService.cs` 目前没有明日方舟注册表/配置键。
* `src/Starward/Features/Gacha/GachaLogService.cs` 是抽卡记录服务抽象；现有实现为 Genshin/StarRail/ZZZ。
* `src/Starward/AppConfig.ServiceProvider.cs` 注册现有抽卡 client/service。
* 研究输出将写入 `research/arknights-gacha-settings.md`。
