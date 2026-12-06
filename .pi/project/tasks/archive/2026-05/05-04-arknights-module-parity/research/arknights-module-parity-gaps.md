# Research: Arknights module parity gaps

- Task: `.pi/project/tasks/05-04-arknights-module-parity`
- Date: 2026-05-05
- Scope: repository inspection only

## Current Arknights coverage

### Game identity and selector

- `GameBiz` defines `arknights` and `arknights_cn`, includes `arknights_cn` in `AllGameBizs`, marks it known, and maps the game name to `CoreLang.Game_Arknights`.
- `GameBizIcon` maps Arknights to `Assets/Image/icon_arknights.jpg`.
- `GameBizDisplay` maps Arknights to `Assets/Image/thumbnail_arknights.jpg` and falls back to a visible game name when no HoYoPlay logo exists.
- `BackgroundService` maps Arknights to `Assets/Image/bg_arknights.png`.

### Feature gating

- `GameFeatureConfig.arknights_cn` currently exposes `GameLauncherPage`, `GameSettingPage`, and `GachaLogPage`.
- `GameLauncherService.IsHoYoPlayGame` returns false for Arknights because there is no `GameId.FromGameBiz` mapping.
- Unsupported HoYoPlay features are gated through `CanCheckGamePackage`, `CanRepairGame`, `CanPreDownloadGame`, and `GetUnsupportedGameFeatureMessage`.
- `Lang.GameLauncher_ArknightsUnsupportedFeatures` documents that Arknights only supports manual install path and custom launcher executable while download/update/pre-download/repair/package info are unavailable.

### Launcher and settings

- `GameLauncherPage.CheckGameVersion` has a non-HoYo branch: an install path without a direct launch configuration remains `InstallGame` and shows the unsupported-feature warning; if a third-party tool is enabled, it becomes `StartGame`.
- `GameLauncherService.StartGameAsync(GameBiz)` starts the configured third-party tool and applies common start arguments / popup-window options.
- `GameLauncherSettingDialog` hides package details for non-HoYo games and keeps basic install path / custom background / start argument style settings available.
- `GameSettingPage` enables base settings when a local version or third-party tool exists, but resolution/language/graphics settings are limited to existing HoYo games.

### Gacha

- Arknights has dedicated API/client/model files under `src/Starward.Core/Gacha/Arknights`.
- `AppConfig.ServiceProvider` registers `ArknightsGachaClient` and `ArknightsGachaService`.
- `GachaLogPage` selects `ArknightsGachaService`, uses the Arknights icon, hides URL/cloud-game entries, and shows Arknights token-based sync commands.
- `ArknightsGachaService` supports token sync from Hypergryph account center, category persistence, pagination cursor handling, stats, JSON export, Excel export, and JSON import.
- `DatabaseService.Sql_v19` creates `ArknightsGachaCategory` and `ArknightsGachaItem` with cursor indexes.

## Gaps to verify or fix

### P0 / compile blockers

- Windows build must be executed after implementation. This cannot be considered done from WSL-only inspection.

### P1 / likely user-facing parity gaps

- Arknights is exposed on `GameSettingPage`, but the page uses no Arknights emoji/fallback asset in `OnNavigatedTo`. The page can still work, but the empty emoji area may look unfinished compared with other modules.
- Arknights launcher baseline depends on "third-party tool" configuration for direct launch. The implementation agent should verify that the setting dialog clearly exposes this path for Arknights and that the start button state is understandable after choosing an install path.
- `GameLauncherService.GetGameExeName(GameBiz)` returns null for Arknights. This is intentional for HoYoPlay package/version checks, but any shared logic that assumes an exe name for screenshots, process detection, or settings should be audited. Do not add a guessed exe name unless the repo has a reliable Arknights install layout source.
- `GameFeatureConfig.arknights_cn` does not include `ScreenshotPage`. If Arknights screenshots are just user-managed/external folders, the implementation agent should decide whether to keep this out of scope or expose the generic screenshot gallery with manual folders.

### P2 / gacha polish and consistency

- Arknights gacha sync input strings are currently hard-coded Chinese in `GachaLogPage.xaml.cs`; existing multilingual UI generally uses `Lang.*` resources. Add localization only if the surrounding Arknights gacha strings are user-facing in all languages.
- Arknights gacha import success text is hard-coded Chinese in `ArknightsGachaService.ImportGachaLog`.
- `ArknightsGachaService.GetGachaTypeStats` reassigns item pity in the 5-star section using `RankType == 5`; verify whether this is intended as 5-star pity or a copy/paste issue. The six-star pity path uses `RankType == 6`.
- Arknights category ordering currently sorts by `Id`; if official categories are dynamic and user-visible, verify whether API order should be preserved. This is not a blocker unless runtime testing shows confusing order.

## Out-of-scope gaps

- Do not add HoYoPlay install/update/pre-download/repair/package support for Arknights without a reliable upstream source.
- Do not add HoYoLAB/Miyoushe game record pages for Arknights; the current repository only has Arknights gacha account-center integration.
- Do not guess global/Bilibili Arknights variants; `GameBiz` currently only declares `arknights_cn`.

## Suggested implementation focus

1. Audit compile/runtime failures around `CurrentGameId == null` for Arknights launcher/settings/gacha paths.
2. Fix clear Arknights visual polish gaps, especially empty emoji/fallback imagery on `GameSettingPage`.
3. Localize or otherwise clean the hard-coded Arknights user-facing gacha strings if the implementation scope stays small.
4. Run Windows build and open the built exe per `research/windows-build-run-verification.md`.
