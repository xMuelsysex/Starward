# 鹰角动态启动器视觉资源

## Goal

为已验证的鹰角公开视觉资源补 GameBiz-based provider，让明日方舟等鹰角游戏在启动器背景/视觉体验上尽量向 HoYoPlay 的背景切换体验对齐，同时保持静态资源 fallback 和 provider 边界。

## HoYo Baseline

- HoYoPlay 游戏有 `CurrentGameId`，`GameLauncherPage.InitializeBackgameImageSwitcherAsync()` 通过 `BackgroundService.GetGameBackgroundsAsync(CurrentGameId)` 加载可切换背景。
- HoYoPlay 游戏可显示 `Border_SwitchBackgroundImage` / `PipsPager_SwitchBackgroundImage`，支持多个背景/视频背景切换。
- HoYoPlay 背景服务和缓存路径依赖 HoYoPlay GameId/content contract。

## Hypergryph Current Status

- `arknights_cn` / `arknights_bilibili` / global / Endfield 均无 HoYoPlay `GameId`，当前 `CurrentGameId is null` 时背景切换 UI 直接隐藏。
- 仓库已有静态 fallback：`bg_arknights.png`、`icon_arknights.jpg`、`thumbnail_arknights.jpg`，以及近期工作树中的 `bg_endfield.jpg` / `thumbnail_endfield.jpg`。
- `.pi/project/spec/backend/hypergryph-launcher-content.md` 已记录：`get_main_bg_image` 是已验证的 Arknights CN public visual-assets source，但运行时 provider 仍 Deferred/Limited-Go。
- `get_main_bg_image` 只证明公开视觉资源，不证明包体、feed、账号、repair、predownload 或 red-dot 能力。

## Requirements

- 设计并实现 GameBiz-based Hypergryph visual-assets provider，不要求也不伪造 HoYoPlay `GameId`。
- 仅对已验证 GameBiz/能力开放动态视觉资源；初始目标应限于 `arknights_cn`，其他渠道/Endfield 需独立证据或继续使用静态 fallback。
- 请求只使用公开 `http/https` endpoint，不发送账号 token、Cookie、device secret、真实 device id、HoYoPlay identifiers 或本地 launcher 私有值。
- 接受 `get_main_bg_image` 返回的 public image URL 和 md5；非 HTTP(S)、空 URL、下载失败、JSON 失败、校验失败时静默回退到静态背景。
- 运行时缓存应是可删除的派生缓存；不得影响现有 HoYoPlay 背景缓存语义。
- `GameLauncherPage.InitializeBackgameImageSwitcherAsync()` 应能在 `CurrentGameId is null` 且 Hypergryph visual-assets capability 存在时显示可切换/可更新背景；否则保持当前隐藏行为。
- HoYoPlay 背景切换行为不得回归。

## Acceptance Criteria

- [ ] `CurrentGameId is null` 的已验证 Hypergryph visual-assets 游戏不再被 HoYo-only branch 永久挡住。
- [ ] `arknights_cn` 可从官方 public visual-assets endpoint 获取动态主背景并显示/缓存。
- [ ] 网络失败、无效 URL、MD5 不匹配或 unsupported GameBiz 时使用静态 fallback。
- [ ] HoYoPlay 游戏继续使用原 `BackgroundService.GetGameBackgroundsAsync(GameId)` 和现有背景切换 UI。
- [ ] 未验证 Hypergryph 游戏不会调用视觉资源 endpoint。
- [ ] 请求/日志/缓存中不包含 token、Cookie、device secret、真实 device id 或 HoYoPlay identifiers。
- [ ] `./build.ps1` 或最近等价 .NET build 通过。

## No-Go / Out of Scope

- 不实现视频背景播放，除非另有任务证明 `video_url` contract。
- 不使用 `get_banner` 图片替代 launcher background contract。
- 不删除静态 Arknights/Endfield fallback 资源。
- 不将 Endfield 官网图片视作 runtime visual-assets provider proof。
- 不把该任务扩展到 package/feed/announcement/account/repair/predownload 能力。

## Notes

- 相关规格：`.pi/project/spec/backend/hypergryph-launcher-content.md` 第 13 节。
- 优先保持 KISS：先做单图动态背景 + 静态 fallback，不做多图轮播预留，除非官方 endpoint 明确提供多个资源。

## Implementation Summary

- Added `HypergryphGameCapability.LauncherVisualAssets` and enabled it only for `arknights_cn`.
- Added `HypergryphClient.GetLauncherVisualAssetsAsync(GameBiz)` for `get_main_bg_image` via the public `batch_proxy` endpoint.
- Added visual-asset response models and source-generated JSON context entries.
- Added GameBiz-based `BackgroundService.GetGameBackgroundsAsync(GameBiz)` / `GetSuggestedGameBackgroundAsync(GameBiz)` path with HTTP(S) URL validation, MD5 validation, checksum verification, and static/custom fallback.
- Updated `AppBackground` so `CurrentGameId is null` can load verified Hypergryph dynamic backgrounds instead of only using cached/static fallback.
- Updated `GameLauncherPage.InitializeBackgameImageSwitcherAsync()` so verified GameBiz-only backgrounds are not blocked by the HoYoPlay-only branch; `arknights_cn` dynamic background gets a bundled fallback entry for a visible two-choice switcher.
- HoYoPlay `GameId` background service path remains unchanged for HoYoPlay games.

## Validation

- Live public endpoint probe for `arknights_cn` `get_main_bg_image` returned an HTTP(S) URL under `https://hg-utils-public.hycdn.cn/...`, MD5 `df46325aa5582f67cd0f980324369384`, and empty `video_url`.
- Static search verified `LauncherVisualAssets` is enabled only for `arknights_cn`; unsupported Hypergryph games do not enter `GetLauncherVisualAssetsAsync` because the BackgroundService path is gated by `HypergryphGameRegistry.HasCapability(..., LauncherVisualAssets)`.
- Static search verified no token, Cookie, authorization header, account header, real device id, device secret, HoYoPlay launcher id, or private local blob is used by the visual-assets request path.
- `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed. A later run emitted only existing warnings in unrelated GameRecord/Gacha/Overlay paths.
- `git diff --check -- "src/Starward.Core/Hypergryph" "src/Starward/Features/Background" "src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs"` passed.
