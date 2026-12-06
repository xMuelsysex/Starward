# Research: Arknights gacha and Windows settings

- Query: Research Arknights PC/CN support needed to adapt Starward game frameworks: official gacha-record availability, whether Starward should enable gacha sync, likely Windows settings storage, and constraints without HoYoPlay GameId.
- Scope: mixed
- Date: 2026-05-03

## Findings

### Files found

- `src/Starward.Core/GameBiz.cs` - Arknights is already represented as `GameBiz.arknights_cn`, included in `AllGameBizs`, marked known, and localized as the Arknights game family.
- `src/Starward.Core/HoYoPlay/GameId.cs` - `GameId.FromGameBiz` maps HoYo game regions only; it currently returns `null` for Arknights because no Arknights HoYoPlay `GameId` exists.
- `src/Starward.Core/HoYoPlay/LauncherId.cs` - `LauncherId.FromGameBiz` explicitly returns `null` for `GameBiz.arknights_cn`, then falls through to HoYo launcher IDs for other `_cn`/`_global` patterns.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs` - Arknights is treated as a non-HoYoPlay game; direct launch is available only when a third-party tool path is configured.
- `src/Starward.Core/Gacha/GachaLogClient.cs` - current gacha import depends on HoYo-style web cache URLs and HoYo public gacha APIs; no Arknights branch exists.
- `src/Starward/Features/GameSetting/GameSettingService.cs` - existing game settings are registry-backed Unity keys for HoYo games: resolution/fullscreen values are read and written under each `GameBiz.GetGameRegistryKey()`.
- `src/Starward.Core/GameRegistry.cs` - game configuration registry keys are listed for HoYo/miHoYo/Cognosphere games only; no Hypergryph/Arknights key is defined yet.

### Code patterns

- Arknights region constants exist in `GameBiz` at `src/Starward.Core/GameBiz.cs:56` and `src/Starward.Core/GameBiz.cs:57`; `arknights_cn` is listed in `AllGameBizs` at `src/Starward.Core/GameBiz.cs:85`.
- `GameBiz.IsKnown()` accepts `arknights_cn` at `src/Starward.Core/GameBiz.cs:113`, and `ToGameName()` maps the Arknights family to `CoreLang.Game_Arknights` at `src/Starward.Core/GameBiz.cs:137`.
- `GameBiz.GetGameRegistryKey()` has no Arknights case and falls back to `HKEY_CURRENT_USER` at `src/Starward.Core/GameBiz.cs:151` through `src/Starward.Core/GameBiz.cs:167`; using existing settings code without adding an Arknights key would read/write the wrong registry location.
- `GameId.FromGameBiz()` only returns HoYo `GameId` values and returns `null` for unmatched game regions at `src/Starward.Core/HoYoPlay/GameId.cs:21` through `src/Starward.Core/HoYoPlay/GameId.cs:41`.
- `LauncherId.FromGameBiz()` explicitly returns `null` for Arknights at `src/Starward.Core/HoYoPlay/LauncherId.cs:48`, preventing accidental use of HoYo launcher APIs.
- `GameLauncherService.IsHoYoPlayGame()` is defined as `GameId.FromGameBiz(gameBiz) is not null` at `src/Starward/Features/GameLauncher/GameLauncherService.cs:42` through `src/Starward/Features/GameLauncher/GameLauncherService.cs:45`; Arknights is therefore outside package check/repair/predownload support.
- `GameLauncherService.CanDirectLaunchGame()` allows direct launch for HoYoPlay games or when a third-party tool path is enabled at `src/Starward/Features/GameLauncher/GameLauncherService.cs:77` through `src/Starward/Features/GameLauncher/GameLauncherService.cs:80`.
- `GameLauncherService.GetUnsupportedGameFeatureMessage()` returns an Arknights-specific unsupported-feature message at `src/Starward/Features/GameLauncher/GameLauncherService.cs:84` through `src/Starward/Features/GameLauncher/GameLauncherService.cs:87`.
- Generic third-party launch reads `AppConfig.GetStartArgument(gameBiz)`, chooses `runas` for `.exe`/`.bat`, and starts the configured executable at `src/Starward/Features/GameLauncher/GameLauncherService.cs:360` through `src/Starward/Features/GameLauncher/GameLauncherService.cs:387`.
- Existing HoYo launch appends custom start arguments and optional `-popupwindow` at `src/Starward/Features/GameLauncher/GameLauncherService.cs:448` through `src/Starward/Features/GameLauncher/GameLauncherService.cs:460`.
- HoYo gacha URL extraction scans game-local Chromium web cache files at `src/Starward.Core/Gacha/GachaLogClient.cs:114` through `src/Starward.Core/Gacha/GachaLogClient.cs:167`, using HoYo gacha page URL prefixes at `src/Starward.Core/Gacha/GachaLogClient.cs:171` through `src/Starward.Core/Gacha/GachaLogClient.cs:182`.
- Existing resolution/fullscreen settings use Unity registry value names including `Screenmanager Resolution Width_h182942802`, `Screenmanager Resolution Height_h2627697771`, `Screenmanager Is Fullscreen mode_h3981298716`, and `Screenmanager Fullscreen mode_h3630240806` at `src/Starward/Features/GameSetting/GameSettingService.cs:14` through `src/Starward/Features/GameSetting/GameSettingService.cs:31`.
- HoYo resolution reads and writes are implemented in `GameSettingService.GetGameResolutionSetting()` and `SetGameResolutionSetting()` at `src/Starward/Features/GameSetting/GameSettingService.cs:39` through `src/Starward/Features/GameSetting/GameSettingService.cs:113`.
- `GameRegistry` only defines `GamePath_*` keys for HoYo games at `src/Starward.Core/GameRegistry.cs:30` through `src/Starward.Core/GameRegistry.cs:52`.

### External references

- Official Arknights user center page exists at `https://ak.hypergryph.com/user/inquiryGacha`. Fetching it returned the official personal-center shell with title `个人中心-明日方舟 | 鹰角网络` and the user-center bundle `https://web.hycdn.cn/arknights/user/index.842215.js`.
- The official user-center JavaScript route table includes a `寻访记录` / `HEADHUNTING HISTORY` page at `/user/headhunting`, and legacy `/user/inquiry` redirects to `/user/headhunting`.
- The official user-center JavaScript calls authenticated endpoints under `/user/api/inquiry`: `/diamond`, `/gacha/cate`, and `/gacha/history`.
- Verified unauthenticated request: `https://ak.hypergryph.com/user/api/inquiry/gacha/history?uid=0&category=0&size=10` returns HTTP 401 with `{"message":"未登录","reason":"UN_LOGIN"}`. `https://ak.hypergryph.com/user/api/inquiry/gacha/cate?uid=0` behaves the same.
- The official user-center JavaScript adds `x-account-token` from Hypergryph account SDK token retrieval and `x-role-token` from role metadata before calling protected endpoints. This is a web/account-center auth flow, not a game-client web-cache URL flow like HoYo gacha logs.
- Official launcher endpoint `https://launcher.hypergryph.com/launcher/get_latest_launcher?appcode=abYeZZ16BPluCFyT&channel=1&sub_channel=1&ta=arknights` was probed and returned a Windows executable payload, confirming the endpoint is a binary launcher download path rather than HoYoPlay-style metadata JSON.
- Unity's Windows player normally stores per-game preferences under `HKCU\Software\<CompanyName>\<ProductName>` using `PlayerPrefs`; Starward already relies on Unity registry values for HoYo games. For Arknights CN, the most likely settings store is a Hypergryph/Arknights Unity registry key under `HKEY_CURRENT_USER\Software\Hypergryph\...`, but the exact product-key name was not verified in this Linux/WSL environment.

### Implementation implications

- Do not enable existing HoYo gacha sync for Arknights by simply adding `GameBiz.arknights_cn` to `GachaLogClient`; the acquisition mechanism is different. HoYo import expects an authkey URL found in game web cache, while official Arknights headhunting history is behind the account center and role-token headers.
- Current safest product behavior is to keep Arknights gacha sync disabled or hidden until a dedicated Hypergryph login/role-token flow is designed. If exposed early, show a clear unsupported/not-yet-available message instead of reusing HoYo URL parsing.
- Arknights can remain a non-HoYoPlay game. Implementation should avoid HoYo package check, repair, predownload, launcher metadata, game notices, and login-auth-ticket flows.
- Launch support can use the existing third-party tool path/start-argument path for now. For richer support, detect the official Hypergryph launcher or game executable separately from HoYoPlay, not via `GameId`/`LauncherId`.
- Game settings support needs a dedicated Arknights registry key before reading/writing resolution/fullscreen. Reusing `GameBiz.GetGameRegistryKey()` as-is would point at `HKEY_CURRENT_USER` and is unsafe.
- If Arknights is Unity-based, candidate settings are the same Unity `Screenmanager ..._h*` registry values already represented in `GameSettingService`, but the exact Arknights key path and fullscreen mode semantics must be confirmed on a Windows machine with the PC client installed before writing values.

### Related specs

- `.pi/project/spec/backend/index.md` - backend/service, registry, environment, and logging guidance.
- `.pi/project/spec/backend/environment.md` - relevant for Windows registry/config-path behavior.
- `.pi/project/spec/frontend/index.md` - relevant if hiding/showing Arknights UI features.
- `.pi/project/spec/shared/index.md` and `.pi/project/spec/shared/code-quality.md` - shared C# quality guidance.
- `.pi/project/spec/guides/cross-layer-thinking-guide.md` - relevant because feature state crosses selector UI, launcher service, settings service, and persistence.
- `.pi/project/spec/guides/semantic-change-checklist.md` - relevant if adding persisted Arknights config semantics.

## Caveats / Not Found

- No active Trellis task was set in this session (`task.py current --source` reported none), so the research path was taken from the caller-provided task directory.
- The exact Arknights CN Windows registry key was not verified. Need confirmation on Windows with the official PC client installed, ideally using `reg query HKCU\Software /s /f "Arknights"` and `reg query HKCU\Software /s /f "明日方舟"` plus checking likely `Hypergryph` keys.
- The exact game executable path/name and launcher registry uninstall key were not verified. Avoid hardcoding until a Windows installation sample is available.
- Authenticated gacha response shape was not captured because no account/role tokens were used. The endpoint existence and required auth headers are verified from the official user-center bundle and unauthenticated 401 responses only.
- Official Arknights headhunting history may be limited by account-center retention/window rules; this was not verified from an authenticated account.
- No external source confirmed that Arknights stores resolution/fullscreen through the same Unity `Screenmanager` keys; that is an inference from Unity conventions and Starward's existing HoYo Unity settings implementation.
