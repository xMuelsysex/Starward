# Validation

Date: 2026-05-26

## Static Checks

- `rg -n "ak\\.hypergryph\\.com/news|ak-webview|HGSDK|HgGameJsBridge|getToken|getPlayerToken|getPlayerInfo|Cookie|Authorization|device|secret|GetGameNoticeUrl|IsNoticeAlertAsync|miHoYoGameJSSDK|ExecuteScriptAsync|AddScriptToExecuteOnDocumentCreatedAsync" "src/Starward/Features/GameLauncher" ".pi/project/tasks/05-26-arknights-announcement-entry-button"`
  - Arknights window loads `https://ak-webview.hypergryph.com/gameBulletin`.
  - Arknights window uses only a minimal WebView2 document-created script for `HGSDK.postMessage` close/open-url handling.
  - `getPlayerToken` and `getPlayerInfo` are explicitly not serviced.
  - HoYo notice URL / alert API / `miHoYoGameJSSDK` remain in HoYo-only code paths.
  - `IsNoticeAlertAsync` remains after the `CurrentGameId is null` guard, so Arknights does not call the HoYo alert API.
- `rg -n "Skland|森空岛|OpenSkland|IsSkland|www\\.skland|zonai\\.skland|web/v1" "src" ".pi/project/spec" ".pi/project/tasks/05-26-arknights-announcement-entry-button"`
  - Runtime code only adds an external-browser launcher side-bar entry for public `https://www.skland.com/game/...` pages.
  - Runtime code does not call `zonai.skland.com` signed content, account, attendance, player, or auth-refresh endpoints.
  - CN/Bilibili Arknights map to `https://www.skland.com/game/arknights`; CN/Bilibili Endfield map to `https://www.skland.com/game/endfield`; global entries remain hidden until separately proven.
- `git diff --check -- "src/Starward/Features/GameLauncher/GameBannerAndPost.xaml.cs" "src/Starward/Features/GameLauncher/ArknightsAnnouncementWindow.xaml" "src/Starward/Features/GameLauncher/ArknightsAnnouncementWindow.xaml.cs" ".pi/project/tasks/05-26-arknights-announcement-entry-button/prd.md" ".pi/project/tasks/05-26-arknights-announcement-entry-button/design.md" ".pi/project/tasks/05-26-arknights-announcement-entry-button/implement.md"`
  - Passed; Git reported only the expected LF-to-CRLF working-copy notice for `GameBannerAndPost.xaml.cs`.

## Public Skland Recheck

- `HEAD https://www.skland.com/game/arknights`
  - Returned `200`, `text/html`.
- `GET https://www.skland.com/game/endfield`
  - Returned `200` and visible page content includes 明日方舟, 终末地, and 森空岛 markers.
- `GET https://zonai.skland.com/web/v1/game`
  - Returned anonymous config entries for `gameId=1` 明日方舟 and `gameId=3` 明日方舟：终末地.
  - This remains community/config evidence only; it is not package/feed/account capability evidence.
- Follow-up anonymous probes for `web/v1/bulletins/list`, `web/v1/rec/index`, and `web/v1/feed/index` for `gameId=1` and `gameId=3` still do not qualify as public backend contracts because useful content requests require the official frontend signing/device context (`timestamp`, `sign`, `did`, `platform`, `vname`).

## Public Official Website Recheck

- `HEAD https://ak.hypergryph.com/`
  - Returned `200`, `text/html; charset=utf-8`.
- `GET https://ak.hypergryph.com/`
  - Returned `200`; title is `明日方舟 - Arknights`.
- `HEAD https://www.arknights.global/`
  - Returned `200`, `text/html`.
- `GET https://www.arknights.global/`
  - Returned `200`; title is `Arknights`.
- `GET https://www.arknights.global/api/resource/game-download-link?index=1&size=999`
  - Returned `200`, `application/json`.
  - The official frontend uses `/api/resource/game-download-link`; direct `/resource/game-download-link` returns the SPA HTML shell.
  - `WinLink` currently points to `https://play.google.com/pc-store/games/details?id=com.YoStarEN.Arknights&pcampaignid=dev-website-badge-en&sredirect=1`, a Google Play Games PC store page, not Starward-readable Windows package metadata.
- `GET https://www.arknights.global/api/resource/version`
  - Returned `200`, `application/json`.
  - The payload contains presentation fields such as `versionName`, images, videos, and character avatars; it does not provide package URLs, sizes, MD5s, appcode/channel/sub_channel, or a Windows `get_latest` contract.
- `HEAD https://endfield.hypergryph.com/`
  - Returned `200`, `text/html; charset=utf-8`.
- `GET https://endfield.hypergryph.com/`
  - Returned `200`; title is `《明日方舟：终末地》官方网站-Arknights: Endfield`.
- `HEAD https://endfield.gryphline.com/`
  - Returned `200`, `text/html; charset=utf-8`.
- `GET https://endfield.gryphline.com/`
  - Returned `200`; title is `Arknights: Endfield - Over the Frontier, Into the Front`.
- These pages are public website-entry evidence only; they do not prove package/feed/account/repair/predownload capabilities.

## Build

- `./build.ps1`
  - Passed.
  - Native launcher stage completed with `0` warnings and `0` errors.
  - Managed publish still reports existing nullable, MVVM Toolkit, and trim warnings elsewhere in the repository; no build error was introduced by this task.

## Multi-Channel Capability Matrix

- `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal`
  - Passed with `0` errors.
  - Existing warnings remain in `RunningGameService`, `GameLauncherPage`, and `GenshinBeyondGachaPage`.
- PowerShell reflection against `src/Starward.Core/bin/x64/Debug/net10.0/Starward.Core.dll` verified the current `HypergryphGameRegistry` matrix:

| GameBiz | HypergryphGameId | PackageMetadata | PackageInstall | LauncherFeed | Repair | Predownload | AnnouncementWindow | AnnouncementRedDot |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `arknights_cn` | `GzD1CpaWgmSq1wew/1/1` | true | true | true | false | false | true | false |
| `arknights_global` | null | false | false | false | false | false | false | false |
| `arknights_bilibili` | `GzD1CpaWgmSq1wew/2/2` | true | true | false | false | false | true | false |
| `endfield_cn` | null | false | false | false | false | false | false | false |
| `endfield_global` | null | false | false | false | false | false | false | false |
| `endfield_bilibili` | null | false | false | false | false | false | false | false |

- `./build.ps1 -Architecture x64`
  - Passed.
  - Managed publish emitted the same existing warnings as above.
  - Native launcher stage completed with `0` warnings and `0` errors.
- 2026-05-26 follow-up after adding the public Skland launcher side-bar entry:
  - `git diff --check` passed; Git reported only expected LF-to-CRLF working-copy notices.
  - `rg -n "zonai\\.skland|web/v1/auth|web/v1/feed|web/v1/rec|web/v1/bulletins|api/v1/game/player|account/info/hg|sign|did|Cookie|Authorization" "src/Starward/Features/GameLauncher"` returned no runtime matches.
  - `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing warnings remain in unrelated code paths.
  - `./build.ps1 -Architecture x64` passed; managed publish emitted existing warnings, and native launcher stage completed with `0` warnings and `0` errors.
- 2026-05-26 follow-up after adding the public official website launcher side-bar entry:
  - Runtime code maps Arknights/Endfield GameBiz values only to verified public official website URLs and opens them through `Launcher.LaunchUriAsync`.
  - `arknights_global` and `endfield_global` get public website entries while package/feed/account capabilities remain unchanged.
  - `git diff --check` passed; Git reported only expected LF-to-CRLF working-copy notices.
  - `rg -n "GetLatestGameAsync|GetLauncherContentAsync|GetGameContentAsync|GameNoticeClient|IsNoticeAlertAsync|zonai\\.skland|web/v1/auth|web/v1/feed|web/v1/rec|web/v1/bulletins|api/v1/game/player|account/info/hg|Cookie|Authorization|sign|did" "src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs" "src/Starward/Features/GameLauncher/GameLauncherPage.xaml"` returned no runtime matches.
  - `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing warnings remain in unrelated code paths.
  - `./build.ps1 -Architecture x64` passed; managed publish emitted existing warnings, and native launcher stage completed with `0` warnings and `0` errors.
- 2026-05-26 follow-up after adding Endfield local executable identity:
  - `endfield_cn` and `endfield_global` use local-only `ExecutableName = "Endfield.exe"` for user-located direct launch/process tracking/screenshot folder naming.
  - `endfield_bilibili` remains without `LocalIdentity` because no Bilibili Endfield PC client/install layout was verified.
  - This does not enable Endfield package metadata/install, launcher feed, repair, predownload, announcement-window, red-dot, account, battle-record, daily-note, SelfQuery, or cloud-game capabilities.
  - `GameLauncherService.CanDirectLaunchGame(GameBiz)` now requires either an enabled valid custom launch path, or a user-located install folder containing the verified local executable.
- 2026-05-26 follow-up after local-only process detection review:
  - `GameLauncherPage.CheckGameRunningAsync()` now gates GameBiz-only process detection with `GameLauncherService.CanDirectLaunchGame(CurrentGameBiz)` instead of package-install support.
  - This allows local-only entries such as `endfield_cn` / `endfield_global` and custom-launch-only Hypergryph entries to detect an already running process when a verified local executable or custom launch path exists.
  - This does not enable package metadata/install/update/feed/repair/predownload for any unverified target.
- 2026-05-26 follow-up after custom-launch-only process detection review:
  - `GameLauncherService.GetGameProcessAsync(GameBiz)` now falls back to the configured custom launch executable name when a known Hypergryph entry has no verified local executable name.
  - This improves custom-launch-only entries such as `arknights_global` without guessing an executable identity or enabling package/feed/account capabilities.
  - Existing verified local executable identities still take priority for `arknights_cn`, `arknights_bilibili`, `endfield_cn`, and `endfield_global`.
  - `git diff --check` passed; Git reported only expected LF-to-CRLF working-copy notices.
  - `./build.ps1 -Architecture x64` passed; managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher stage completed with `0` warnings and `0` errors.
- 2026-05-26 follow-up after reconciling type-safety specs and final capability matrix:
  - Current `backend/type-safety.md` records that non-HoYoPlay direct launch may use either a valid custom executable path or a verified `LocalIdentity.ExecutableName` in the user-located install folder.
  - Current `backend/type-safety.md` records `Endfield.exe` as verified local-only identity for `endfield_cn` / `endfield_global`, and keeps `endfield_bilibili` without an executable identity.
  - Current `frontend/type-safety.md` records that `arknights_bilibili` may use separately verified package metadata/install and public announcement-window capabilities, while launcher feed, repair, predownload, account, token bridge, and red-dot remain disabled.
  - `git diff --check` passed; Git reported only expected LF-to-CRLF working-copy notices.
  - Static registry query over `src/Starward.Core/Hypergryph/HypergryphGameRegistry.cs` verified:
    - `arknights_cn`: `Arknights.exe`, package metadata/install, launcher feed, announcement window.
    - `arknights_bilibili`: `Arknights.exe`, package metadata/install, announcement window; no launcher feed.
    - `endfield_cn` / `endfield_global`: `Endfield.exe` local identity only.
    - `arknights_global` / `endfield_bilibili`: no effective provider capabilities.
  - Runtime matrix check against a temporary console project referencing `src/Starward.Core/Starward.Core.csproj` verified:

| GameBiz | HypergryphGameId | Exe | PackageMetadata | PackageInstall | LauncherFeed | Repair | Predownload | AnnouncementWindow | AnnouncementRedDot |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `arknights_cn` | `GzD1CpaWgmSq1wew/1/1` | `Arknights.exe` | true | true | true | false | false | true | false |
| `arknights_global` | null | null | false | false | false | false | false | false | false |
| `arknights_bilibili` | `GzD1CpaWgmSq1wew/2/2` | `Arknights.exe` | true | true | false | false | false | true | false |
| `endfield_cn` | null | `Endfield.exe` | false | false | false | false | false | false | false |
| `endfield_global` | null | `Endfield.exe` | false | false | false | false | false | false | false |
| `endfield_bilibili` | null | null | false | false | false | false | false | false | false |

  - `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `./build.ps1 -Architecture x64` passed; managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher stage completed with `0` warnings and `0` errors.
- 2026-05-26 follow-up after adding the local-only locate-game main-button state:
  - Added `GameState.LocateGame` for known non-HoYoPlay entries that have no verified package-install contract and cannot currently direct-launch.
  - The main launcher action now opens the locate-game folder picker for those local-only entries instead of showing the install dialog.
  - `arknights_bilibili` still uses `InstallGame` when no install path exists because its `PackageMetadata` and `PackageInstall` capabilities are separately verified.
  - `arknights_global`, `endfield_cn`, `endfield_global`, and `endfield_bilibili` remain package/feed/account disabled; locating a folder only enables local path/custom-launch behavior where executable evidence exists.
  - Static review verified `ClickStartGameButtonAsync()` routes `LocateGame` to `LocateGameAsync()`, and `StartGameButton.StartGameButtonText` maps the state to `Lang.InstallGameDialog_LocateGame`.
  - `git diff --check` passed; Git reported only expected LF-to-CRLF working-copy notices.
  - `./build.ps1 -Architecture x64` passed; managed publish emitted existing nullable/unreachable-code warnings, and native launcher stage completed with `0` warnings and `0` errors.
- 2026-05-26 follow-up public provider recheck:
  - `GET https://www.arknights.global/api/resource/game-download-link?index=1&size=999` still returns `WinLink=https://play.google.com/pc-store/games/details?id=com.YoStarEN.Arknights&pcampaignid=dev-website-badge-en&sredirect=1`, so Arknights Global remains a Google Play Games PC/store navigation case rather than Starward-readable Windows package metadata.
  - `GET https://www.arknights.global/api/resource/version` still returns presentation data such as `versionName=Retracing Our Steps`; it does not expose package URLs, sizes, MD5 values, appcode/channel/sub_channel, or a `get_latest` equivalent.
  - `GET https://launcher.hypergryph.com/api/game/get_latest?...appcode=GzD1CpaWgmSq1wew&channel=2&sub_channel=2...` still proves Bilibili Arknights package metadata: `version=73.0.0`, `action=1`, 19 packs, `total_size=43200154960`, first pack `production_073-73.0.0-4e297f09ed3-36-bilibili.zip.001`, MD5 `6fe6b1d9ebcd728c69c13735b39ba93b`, size `1073741824`.
  - `POST https://launcher.hypergryph.com/api/proxy/web/batch_proxy` for Bilibili Arknights `channel=2/sub_channel=2` still returns successful but empty launcher content: `banners=[]`, `tabs=[]`; keep `LauncherFeed=false`.
  - `GET https://ak-webview.hypergryph.com/api/game/bulletinList?target=Windows&sub_channel=2` still returns public Arknights bulletin data; this continues to support only the public announcement-window entry and not unread/red-dot/account/token bridge behavior.
  - Endfield candidate `api/game/get_latest` probes for CN `ek6rnk6llxyBPUdX channel=1/sub_channel=1` and global `zePXHT2t4L2tKR4m channel=6/sub_channel=6` still return `action=100`, empty `version`, and `pkg=null`.
  - Endfield launcher installer endpoints may return Windows launcher binaries, but `game/latest/.../Windows` probes still return `404`; this remains launcher-installer evidence only, not a Starward package/install contract.
  - `GET https://zonai.skland.com/web/v1/game` still anonymously returns community configuration for `gameId=1` 明日方舟 and `gameId=3` 明日方舟：终末地; it remains public community-entry evidence only.
- 2026-05-26 follow-up after adding the public official download launcher side-bar entry:
  - Runtime code maps only externally navigable public download/store URLs:
    - `arknights_global` -> the Google Play Games PC store URL returned by the official global website API.
    - `endfield_cn` -> `https://launcher.hypergryph.com/launcher/latest/TKIVNurE23LREGRw?source=official`.
    - `endfield_global` -> `https://launcher.gryphline.com/launcher/latest/CNKz1UJ80EQAzkPn?source=official`.
  - The button is hidden for `arknights_bilibili` because Starward already has a verified Bilibili package/install contract and no separate Bilibili official launcher-download page is proven.
  - The button is hidden for `endfield_bilibili` because no Bilibili Endfield PC launcher/download contract is proven.
  - Runtime code opens those URLs only through `Launcher.LaunchUriAsync`; it does not call Hypergryph package/feed APIs, Skland signed APIs, HoYo notice APIs, account APIs, or Starward install/update/repair flows.
  - `arknights_global` and Endfield package/feed/account capabilities remain unchanged and disabled where not separately verified.
  - The official-download button tooltip uses existing localized `Lang.UpdatePage_DownloadInstaller` text instead of hard-coded Chinese, so global/Endfield entries do not regress localized UI.
  - `rg -n "OpenOfficialDownload|GetOfficialDownloadUri|launcher/latest|play.google.com/pc-store|LaunchUriAsync|InstallGameAsync|UpdateGameAsync|Repair|GetLatestGameAsync|GetLauncherContentAsync|GameInstallService|GamePackageService|Skland|Cookie|Authorization|sign|did" "src/Starward/Features/GameLauncher/GameLauncherPage.xaml" "src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs"` verified the official-download command only maps documented URLs and opens them through `Launcher.LaunchUriAsync`; install/update/repair references remain in existing separate launcher actions.
  - Direct URL probes verified the mapped targets are public navigation/download redirects:
    - Arknights Global Google Play Games PC URL returns `302` to `https://play.google.com/store/apps/details?id=com.YoStarEN.Arknights...`.
    - Endfield CN `https://launcher.hypergryph.com/launcher/latest/TKIVNurE23LREGRw?source=official` returns `302` to an official `launcher-sign.hycdn.cn/.../HypergryphLauncher_...exe` URL.
    - Endfield Global `https://launcher.gryphline.com/launcher/latest/CNKz1UJ80EQAzkPn?source=official` returns `302` to an official `launcher.hg-cdn.com/.../GryphlineLauncher_...exe` URL.
  - `git diff --check` passed; Git reported only expected LF-to-CRLF working-copy notices.
  - `./build.ps1 -Architecture x64` passed after the localized tooltip update; managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher stage completed with `0` warnings and `0` errors.

## Manual UI Status

- Not run in this session.
- Static implementation verifies the right-side existing `Button_InGameNotices` is shown for `arknights_cn` when `HasPostGroups` is true, with `IsGameNoticesAlert = false`.
- Static implementation verifies the WebView page right-top `X` can close through official `HGSDK.postMessage({ type: "close" })`, with a click-capture fallback on the current close-button class.

## 2026-05-26 Follow-up Audit: Multi-Channel Local UI Safety

- Reviewed `GameLauncherPage`, `GameLauncherSettingDialog`, `InstallGameDialog`, `GameSettingPage`, `GameLauncherService`, `HypergryphGameRegistry`, and `HypergryphGameId` for GameBiz-only Arknights/Endfield routes.
- `GameLauncherSettingDialog` package metadata view is gated by `GameLauncherService.CanCheckGamePackage(CurrentGameBiz)`.
  - `arknights_bilibili` can show package metadata because `PackageMetadata=true` and `LauncherIdentity=GzD1CpaWgmSq1wew/channel=2/sub_channel=2` are separately verified.
  - `arknights_global`, `endfield_cn`, `endfield_global`, and `endfield_bilibili` keep the package tab hidden because package metadata is not verified.
- `GameLauncherSettingDialog` repair controls are gated by `GameLauncherService.CanRepairGame(CurrentGameBiz)`.
  - Hypergryph repair remains false for all current Arknights/Endfield entries.
  - `RepairGameInternalAsync()` also requires `CurrentGameId is not null`, so GameBiz-only entries cannot fall into the existing HoYo repair task.
- `GameSettingPage` enables resolution/language/graphics branches only for HoYo-style game families (`bh3`, `hk4e`, `hkrpg`, `nap`).
  - Known Hypergryph entries that expose `GameSettingPage` only get Starward-owned base settings such as launch arguments and popup-window mode.
  - No Arknights/Endfield path writes HoYo Unity registry settings through `GameSettingService.SetGameResolutionSetting`, voice language, Star Rail FPS, or Genshin HDR.
- `InstallGameDialog` requires `CanInstallGamePackage(CurrentGameBiz)` before allowing a GameBiz-only install path.
  - If a Hypergryph install path is allowed, it uses `HypergryphGameId.FromGameBiz(GameBiz)` and `HypergryphClient.GetLatestGameAsync(...)`; unverified entries have no `HypergryphGameId` and do not enter package execution.
- `GameLauncherPage` install/update/resume/predownload actions all check `CanInstallGamePackage` or `CanPreDownloadGame` before starting tasks.
  - Unverified local-only entries route to locate/custom-launch behavior instead of package metadata/update/repair/predownload flows.

## 2026-05-26 Follow-up Audit: Arknights Gacha Channel Boundary

- Reviewed `GachaLogPage`, `ArknightsGachaClient`, `ArknightsGachaService`, and `backend/arknights-gacha-account-center.md`.
- Current Account Center gacha sync remains CN-only:
  - `GameFeatureConfig.arknights_cn` includes `GachaLogPage`; `arknights_bilibili` and `arknights_global` do not.
  - `GachaLogPage` enables the Arknights sync commands only when `CurrentGameBiz.Value == GameBiz.arknights_cn`.
  - `ArknightsGachaService.CurrentGameBiz` is `GameBiz.arknights_cn`.
  - `ArknightsGachaCredentialWindow` and `ArknightsGachaClient` are bound to `https://ak.hypergryph.com/user/headhunting` and `/user/api/inquiry/gacha/*`.
- Do not enable `GachaLogPage` for `arknights_bilibili` or `arknights_global` until a separate task proves that channel's official Account Center/history contract and storage semantics.
- Do not infer Bilibili/global gacha support from package metadata, launcher identity, Skland community config, or shared game family name.

## 2026-05-26 Follow-up Recheck: Skland Public API Boundary

- `HEAD https://www.skland.com/game/arknights` returned `200` / `text/html`.
- `HEAD https://www.skland.com/game/endfield` returned `200` / `text/html`.
- `GET https://zonai.skland.com/web/v1/game` returned `200` / `application/json`, with anonymous public community configuration that includes `gameId=1` 明日方舟 and `gameId=3` 明日方舟：终末地.
- Anonymous direct content probes still do not qualify as public backend contracts:
  - `GET https://zonai.skland.com/web/v1/bulletins/list?gameId=1&cateId=14` returned `401` / `{"code":10000,"message":"请求异常"}`.
  - `GET https://zonai.skland.com/web/v1/rec/index?pageSize=5&gameId=1` returned `401` / `{"code":10000,"message":"请求异常"}`.
  - `GET https://zonai.skland.com/web/v1/feed/index?pageSize=5&gameId=1` returned `401` / `{"code":10000,"message":"请求异常"}`.
  - `GET https://zonai.skland.com/web/v1/bulletins/list?gameId=3&cateId=12` returned `401` / `{"code":10000,"message":"请求异常"}`.
  - `GET https://zonai.skland.com/web/v1/rec/index?pageSize=5&gameId=3` returned `401` / `{"code":10000,"message":"请求异常"}`.
  - `GET https://zonai.skland.com/web/v1/feed/index?pageSize=5&gameId=3` returned `401` / `{"code":10000,"message":"请求异常"}`.
- `GET https://zonai.skland.com/web/v1/auth/refresh` returned `200` with a temporary token, but content APIs still require official frontend signing/device context such as `timestamp`, `sign`, `did`, `platform`, and `vname`.
- `GET https://zonai.skland.com/api/v1/game/player/binding` returned `401` / `{"code":10002,"message":"用户未登录"}`.
- `GET https://web-api.skland.com/account/info/hg` returned `401` / `{"message":"Unauthorized","statusCode":401}`.
- Conclusion remains unchanged: Starward may expose Skland only as public external Web/community navigation for currently mapped CN/Bilibili entries. Do not implement Skland backend feed, announcement list, sign-in, player/account, battle-record, daily-note, SelfQuery, package, or Endfield provider capabilities from these endpoints.

## 2026-05-26 Follow-up Validation: Launcher Side-Bar Tooltip Localization

- Localized the new launcher side-bar public navigation tooltips:
  - `GameLauncherPage_OfficialWebsite` is used by the official website button.
  - `GameLauncherPage_SklandCommunity` is used by the Skland community button.
- Added neutral English resource values in `Lang.resx` and Simplified Chinese values in `Lang.zh-CN.resx`; other locales fall back to the neutral English resource until translated.
- Static search verified no remaining hard-coded `ToolTipService.ToolTip="官网"` or `ToolTipService.ToolTip="森空岛"` in `GameLauncherPage.xaml`.
- Static review confirmed these side-bar entries still only call `Launcher.LaunchUriAsync` for documented public `http/https` URLs.
- This does not add package metadata/install/update/repair/predownload/feed/account capabilities for global Arknights or Endfield, and does not change Bilibili/CN capability gates.
- `git diff --check` passed; Git reported only expected LF-to-CRLF working-copy notices.
- `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Validation: Capability Gate Split

- Rechecked `HypergryphGameRegistry.HasCapability(...)` after splitting provider-bound capabilities from the independently verified public Web announcement window gate.
- Effective gate semantics:
  - `PackageMetadata`, `PackageInstall`, `LauncherFeed`, `Repair`, `Predownload`, and `AnnouncementRedDot` still require verified provider identity when their raw capability flag is set.
  - `AnnouncementWindow` may be true without `LauncherIdentity` only when the descriptor explicitly opts in to the separately verified public `https://ak-webview.hypergryph.com/gameBulletin` contract.
- No new descriptor capability was enabled by this gate split.
- Reflection against `src/Starward.Core/bin/x64/Release/net10.0/Starward.Core.dll` produced the expected effective matrix:

| GameBiz | LauncherIdentity | LocalExe | PackageMetadata | PackageInstall | LauncherFeed | Repair | Predownload | AnnouncementWindow | AnnouncementRedDot |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `arknights_cn` | `GzD1CpaWgmSq1wew/1/1` | `Arknights.exe` | true | true | true | false | false | true | false |
| `arknights_bilibili` | `GzD1CpaWgmSq1wew/2/2` | `Arknights.exe` | true | true | false | false | false | true | false |
| `arknights_global` | null | null | false | false | false | false | false | false | false |
| `endfield_cn` | null | `Endfield.exe` | false | false | false | false | false | false | false |
| `endfield_global` | null | `Endfield.exe` | false | false | false | false | false | false | false |
| `endfield_bilibili` | null | null | false | false | false | false | false | false | false |

- `arknights_bilibili` remains Limited-Go for package metadata/install and the standalone public announcement window only.
- `arknights_global` remains public website/download navigation only.
- `endfield_cn` and `endfield_global` remain local-executable/navigation only; `Endfield.exe` does not imply package/feed/account/announcement support.
- `endfield_bilibili` remains known but has no local executable, package, feed, account, or announcement capability.
- `./build.ps1 -Architecture x64` passed after the capability gate split. Managed publish emitted existing nullable/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Recheck: Non-CN Provider Evidence and Unsupported UX

- Rechecked Bilibili Arknights launcher feed:
  - `POST https://launcher.hypergryph.com/api/proxy/web/batch_proxy` with `channel=2`, `sub_channel=2`, `get_banner`, and `get_announcement` returned `banners=[]` and `tabs=[]`.
  - Keep `arknights_bilibili` `LauncherFeed=false`; the standalone public announcement window remains the only announcement entry for this channel.
- Rechecked Endfield package metadata candidates:
  - CN candidate `GET https://launcher.hypergryph.com/api/game/get_latest?...appcode=ek6rnk6llxyBPUdX&channel=1&sub_channel=1...` still did not return a usable `pkg.packs[]` package contract.
  - Global candidate `GET https://launcher.hypergryph.com/api/game/get_latest?...appcode=zePXHT2t4L2tKR4m&channel=6&sub_channel=6...` returned `400 Bad Request`.
  - Keep Endfield package metadata/install/update/feed/repair/predownload/account/announcement capabilities disabled.
- Rechecked Arknights Global public site APIs:
  - `GET https://www.arknights.global/api/resource/game-download-link?index=1&size=999` still returns `WinLink=https://play.google.com/pc-store/games/details?id=com.YoStarEN.Arknights...`.
  - `GET https://www.arknights.global/api/resource/version` still returns marketing/version presentation fields, not package URLs, sizes, MD5, appcode, channel, sub_channel, or `get_latest` equivalent.
  - Keep `arknights_global` package/feed/account/gacha disabled and expose only public website/download navigation.
- Rechecked Endfield official launcher-download navigation with `GET` because the endpoints reject `HEAD` with `405`:
  - `https://launcher.hypergryph.com/launcher/latest/TKIVNurE23LREGRw?source=official` returns `302` to an official `launcher-sign.hycdn.cn/.../HypergryphLauncher_...exe` URL.
  - `https://launcher.gryphline.com/launcher/latest/CNKz1UJ80EQAzkPn?source=official` returns `302` to an official `launcher.hg-cdn.com/.../GryphlineLauncher_...exe` URL.
  - These remain external navigation/download entries only and are not Starward package metadata.
- Audited local-only runtime paths:
  - `GameLauncherPage` routes known Hypergryph entries with unsupported package capabilities to locate/custom-launch behavior and opens website/download/Skland entries only through `Launcher.LaunchUriAsync`.
  - `ScreenshotPage` and `ScreenshotPage2` build Starward-owned backup folders from verified local executable names or `GameBiz.Value`; they call HoYoPlay config only when `CurrentGameId` is non-null.
  - `GameSettingPage` limits HoYo-style resolution/language/graphics settings to HoYo game families and keeps Hypergryph entries on Starward-owned settings such as startup arguments and custom launch.
- Updated `GameLauncher_HypergryphUnsupportedFeatures` resource text in neutral English and Simplified Chinese so unsupported channels explain that Starward built-in install/update is unavailable while official website/download navigation or custom launcher executable may still be used.
- This wording change does not alter `HypergryphGameRegistry`, provider capabilities, install/update/repair/predownload gates, account/gacha gates, or external API calls.
- `./build.ps1 -Architecture x64` passed after the unsupported-message wording update. Managed publish emitted existing nullable/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Validation: Hypergryph Selector Server Badge

- Added a GameBiz-only selector fallback for known Hypergryph server badges:
  - `GameBizIcon.ShowServerTextBadge` is true only for `HypergryphGameRegistry.IsKnown(GameBiz)`.
  - `GameBizIcon.ServerTextBadge` maps `cn -> CN`, `global -> GL`, and `bilibili -> B`.
- Updated `GameSelector.xaml` to render the text badge in the existing server-icon slots for:
  - the current game icon badge,
  - the server flyout list,
  - the installed-game size list.
- This intentionally does not reuse HoYoPlay / HoYoLAB / Miyoushe server icons for Hypergryph games.
- This is a selector/UI fallback only. It does not change `GameBiz`, `GameId`, `LauncherId`, `HypergryphGameRegistry`, provider capabilities, package/feed/account/gacha gates, install/update behavior, or official URL mappings.
- `./build.ps1 -Architecture x64` passed after the selector badge fallback. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Validation: HoYo-only Launcher State Reset

- Updated `GameLauncherPage.InitializeGameFeature()` to reset HoYo-only launcher UI state before applying the current `GameBiz` feature configuration:
  - `Button_CloudGame.Visibility = Collapsed`
  - `EnableGameAccountSwitcher = false`
  - `GameServers = null`
  - `SelectedGameServer = null`
- This prevents cloud-game, account-switcher, and BH3 server-combo state from leaking when the reused launcher page switches from a HoYo game to a GameBiz-only Hypergryph entry.
- The reset is applied before per-game feature enablement, so HoYo games still opt back into their supported controls through `GameFeatureConfig`.
- This does not change `HypergryphGameRegistry`, provider capabilities, package/feed/account/gacha gates, install/update behavior, or official URL mappings.
- `./build.ps1 -Architecture x64` passed after this reset change. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Validation: Install Dialog Package Metadata Gate

- Added an explicit `HypergryphGameRegistry.HasCapability(GameBiz, PackageMetadata)` check before `InstallGameDialog` fetches Hypergryph package metadata.
- This keeps the install dialog aligned with `GameLauncherService.CanCheckGamePackage(...)`, `GameLauncherService.CanInstallGamePackage(...)`, and the RPC `PrepareHypergryphGamePackageAsync(...)` gate.
- Current verified behavior is unchanged:
  - `arknights_cn` and `arknights_bilibili` can still fetch package metadata because their `PackageMetadata` capability is true.
  - `arknights_global`, `endfield_cn`, `endfield_global`, and `endfield_bilibili` still cannot enter Hypergryph package metadata/install paths.
- The guard prevents a future descriptor with launcher identity but no verified package contract from accidentally calling `get_latest`.
- `./build.ps1 -Architecture x64` passed after this guard. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Validation: GameBiz-only Settings Page Base Settings

- Updated `GameSettingPage.InitializeGameSettingAsync()` so GameBiz-only Hypergryph entries with a valid local launch target can still open Starward-owned base settings even when no `config.ini` version is available.
- This fixes local-only targets such as `endfield_cn` / `endfield_global` after the user locates an install folder containing `Endfield.exe`; they can now use startup arguments and popup-window settings instead of seeing the game-not-installed placeholder.
- The page now resets HoYo-specific state before reinitialization:
  - `StackPanel_Emoji`, `StackPanel_StarRailFPS`, and `StackPanel_GenshinHDR` are collapsed.
  - base/resolution/language/graphics/HDR state is reset before applying the current game.
- Scope remains intentionally narrow:
  - resolution, voice-language, StarRail FPS, and Genshin HDR settings are still enabled only for existing HoYo game families.
  - Hypergryph/Endfield entries do not get registry/config writes, package/feed/account capabilities, or game-internal setting support from this change.
- `./build.ps1 -Architecture x64` passed after this settings-page change. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Validation: GameBiz Install Service Capability Gate

- Added service-layer `GameLauncherService.CanInstallGamePackage(gameBiz)` checks to `GameInstallService.StartInstallAsync(GameBiz, ...)` and `StartUpdateAsync(GameBiz, ...)`.
- This keeps direct GameBiz-based install/update calls aligned with the launcher UI, install dialog, and RPC package preparation gates.
- Current verified behavior is unchanged:
  - `arknights_cn` and `arknights_bilibili` can still start Hypergryph install/update tasks because `PackageInstall` is true.
  - `arknights_global`, `endfield_cn`, `endfield_global`, and `endfield_bilibili` still cannot start Starward package install/update tasks.
- This does not block task lookup or uninstall cleanup for existing local install paths; it only guards executable package install/update entry points.

## 2026-05-26 Follow-up Validation: Local-only Install Task Lookup

- Updated `GameInstallService.GetGameInstallTask(GameBiz)` to return `null` for known local-only Hypergryph entries that have no HoYoPlay `GameId` and no verified Hypergryph launcher identity.
- This removes the hidden exception path when local-only entries such as `arknights_global`, `endfield_cn`, `endfield_global`, and `endfield_bilibili` load launcher/settings UI and merely check whether a package task is running.
- Executable install/update paths still use `GetInstallTaskGameId(GameBiz)` after the `CanInstallGamePackage(gameBiz)` guard, so unsupported targets still cannot start Starward package install/update tasks.
- `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing nullable/unreachable-code/trim warnings remain elsewhere in the repository.
- `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Validation: Channel Capability Matrix Recheck

- Rechecked the current Hypergryph channel matrix in `HypergryphGameRegistry`:
  - `arknights_cn`: package metadata/install, launcher feed, and public announcement window are enabled; repair, predownload, and red-dot remain disabled.
  - `arknights_bilibili`: verified `channel=2` / `sub_channel=2` package metadata/install and the shared public announcement window are enabled; launcher feed, repair, predownload, and red-dot remain disabled.
  - `arknights_global`: no launcher identity, no package/feed/account capability, no announcement window; public website/download navigation only.
  - `endfield_cn` and `endfield_global`: local-only `Endfield.exe` identity is available for user-located direct launch/process tracking; package/feed/account/announcement/repair/predownload remain disabled.
  - `endfield_bilibili`: known selector/settings/screenshot entry only; no local executable, package/feed/account/announcement/repair/predownload capability.
- Rechecked launcher UI routing:
  - `arknights_cn` keeps the feed-side announcement entry when launcher feed post groups exist.
  - `arknights_bilibili` uses the standalone right-side announcement entry because launcher feed remains disabled.
  - Public website/download/Skland buttons use `Launcher.LaunchUriAsync` only and do not call package/feed/account APIs.
  - Unsupported package entries route to locate/custom-launch behavior instead of opening the Starward install dialog.
- Rechecked selector behavior:
  - The default Hypergryph game card follows UI language (`arknights_cn` / `endfield_cn` for Simplified Chinese, global variants otherwise).
  - The server flyout still enumerates known `_cn`, `_global`, and `_bilibili` variants, so Bilibili entries remain selectable for testing.
- Rechecked sensitive-boundary searches:
  - Hypergryph/Arknights GameBiz-only paths still do not map to HoYoPlay `GameId` or `LauncherId`.
  - Announcement paths still do not use HoYo `GameNoticeWindow`, HoYo notice URLs, HoYo red-dot APIs, account token, Cookie, device secret, or private signing.
- Validation commands:
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors. Existing warnings remain in older code paths such as `RunningGameService`, nullable warnings in `GameLauncherPage.InitializeGameServerAsync`, and gacha/database trim warnings.
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Validation: Announcement Bridge Token Boundary Tightening

- Tightened `ArknightsAnnouncementWindow` bridge handling so `getToken` is explicitly rejected along with `getPlayerToken` and `getPlayerInfo`.
- This keeps the implementation aligned with the PRD requirement that the embedded Arknights announcement window must not provide account token, player token, player info, Cookie, device, or private-signing bridge behavior.
- Ordinary public announcement behavior is unchanged:
  - `close` still closes the Starward announcement window.
  - `openUrl` still opens public `http/https` links externally.
  - allowed `ak-webview.hypergryph.com` and `web.hycdn.cn` announcement resources still stay in the WebView.
- Validation commands:
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors.
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `./build.ps1 -Architecture x64` passed after the bridge change. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings; native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-26 Follow-up Recheck: Global and Endfield Provider Evidence

- Rechecked Arknights Global public website APIs:
  - `GET https://www.arknights.global/api/resource/game-download-link?index=1&size=999` still returns a Google Play Games PC store URL for `com.YoStarEN.Arknights`, not Windows package metadata with URLs, sizes, checksums, appcode, channel, or sub-channel.
  - `GET https://www.arknights.global/api/resource/version` still returns presentation/version data only; it does not expose a `get_latest`-style package contract.
  - Keep `arknights_global` as public website/download navigation plus local/custom-launch UI only. Package/feed/account/gacha capabilities remain disabled.
- Rechecked Bilibili Arknights package and feed evidence:
  - `GET https://launcher.hypergryph.com/api/game/get_latest?...appcode=GzD1CpaWgmSq1wew&channel=2&sub_channel=2...` still returns valid package metadata, including `version=73.0.0`, split `pkg.packs[]`, sizes, and MD5 values.
  - Bilibili launcher content probes still return empty `banners=[]` and `tabs=[]`; keep `arknights_bilibili` `LauncherFeed=false`.
  - `arknights_bilibili` remains Limited-Go for package metadata/install and the public announcement-window entry only. Red-dot, repair, predownload, account, token bridge, and launcher feed remain disabled.
- Rechecked Endfield CN/global provider candidates:
  - `api/game/get_latest` candidates for CN `ek6rnk6llxyBPUdX channel=1/sub_channel=1` and global `zePXHT2t4L2tKR4m channel=6/sub_channel=6` still return no usable package contract: `action=100`, empty `version`, and `pkg=null`.
  - Official Endfield launcher URLs redirect to Windows launcher installer binaries such as `HypergryphLauncher_...exe` and `GryphlineLauncher_...exe`; this proves external launcher-download navigation only, not Starward package install/update metadata.
  - `game/latest/.../Windows` remains unproven for PC packages, while observed `game/latest` redirects are Android APK packages.
  - Keep `endfield_cn` and `endfield_global` local-executable/navigation only with `Endfield.exe`; keep package metadata/install/update/feed/repair/predownload/account/announcement disabled.
  - Keep `endfield_bilibili` as known selector/settings/screenshot identity only until a real Bilibili Endfield PC client/install layout and provider contract are verified.
- Rechecked Skland public surface:
  - Anonymous `GET https://zonai.skland.com/web/v1/game` still supports public community-entry evidence for 明日方舟 and 明日方舟：终末地 only.
  - Signed/feed/account/player APIs remain No-Go for runtime integration because useful content/account endpoints require official frontend signing, device context, login, or account authorization.
- No runtime code or capability matrix change was made from this recheck. The existing boundary remains correct: enable only independently verified package/public-Web/local capabilities, and keep unverified provider/account features disabled.

## 2026-05-26 Follow-up Validation: Arknights Announcement PC Target

- Updated `ArknightsAnnouncementWindow` so the embedded Starward PC window loads `https://ak-webview.hypergryph.com/gameBulletin?target=Windows` instead of relying on the official page default `target=Android` list request.
- The window now accepts the current `GameBiz` and rejects unsupported values internally:
  - `arknights_cn` uses the feed-side announcement entry when launcher feed post groups exist.
  - `arknights_bilibili` uses the standalone launcher-side announcement entry because launcher feed remains disabled.
  - `arknights_global` and Endfield values still have `AnnouncementWindow=false` and cannot open this window through the launcher UI capability gate.
- Rechecked official WebView script behavior:
  - `game.d280cd.js` reads only `target` from `window.location.href` for `bulletinList`.
  - The current official page script does not read `channel` or `sub_channel`, so Starward does not append Bilibili channel parameters to the WebView URL.
- Public endpoint hash checks showed `target=Windows`, `target=Windows&sub_channel=2`, and `target=Windows&channel=bilibili` currently return the same public list payload. This supports the shared public announcement-window entry only and still does not prove Bilibili launcher feed, unread/red-dot, account, repair, or predownload capability.
- Static review verified:
  - `GameBannerAndPost` and `GameLauncherPage` both pass `CurrentGameBiz` into `ArknightsAnnouncementWindow`.
  - The bridge still explicitly rejects `getToken`, `getPlayerToken`, and `getPlayerInfo`.
  - Navigation allowlist remains host/path based; `target=Windows` is allowed because the allowed path remains `/gameBulletin`.
- Validation commands:
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing nullable/trim warnings remain elsewhere in the repository.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Validation: Custom-Launch Main Button for No-Exe Hypergryph Entries

- Added `GameState.ConfigureLaunch` for known Hypergryph entries that have neither a verified Starward package-install contract nor a verified local executable identity.
- The main launcher button now shows localized short text:
  - neutral: `Set Startup`
  - zh-CN: `配置启动`
- Clicking that state opens `GameLauncherSettingDialog` directly on the startup/custom executable page through the new `GameLauncherSettingDialogPage.StartupArguments` initial-page parameter.
- This fixes the unsupported UX for entries such as `arknights_global` and `endfield_bilibili`: Starward no longer sends them into a folder-locate flow that cannot prove a runnable executable.
- Existing local/package behavior is unchanged:
  - `arknights_bilibili` still uses package install when no install path exists because its package metadata/install contract is verified.
  - `endfield_cn` and `endfield_global` still use locate/start behavior through verified local `Endfield.exe`.
  - custom launch still requires a configured executable path and does not enable package metadata/install/update/feed/repair/predownload/account capability.
- Validation commands:
  - `rg -n "ConfigureLaunch|StartGameButton_ConfigureLaunch|GameLauncherSettingDialogPage|InitialPage|ShouldConfigureCustomLaunch" "src/Starward" "src/Starward.Language"` verified all new state/resource references are present.
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing nullable/unreachable-code/trim warnings remain elsewhere in the repository.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Validation: Hide Locate Buttons for No-Exe Hypergryph Entries

- Hid the settings-dialog locate/relocate install-folder buttons for known Hypergryph entries that should use custom launch instead of folder discovery.
- Added a `LocateGameAsync()` guard so direct command invocation returns early when folder locating is not meaningful for the selected GameBiz.
- This keeps `arknights_global` and `endfield_bilibili` on the custom executable/startup path instead of offering a folder picker that cannot validate a verified executable name.
- Existing install/local behavior is unchanged:
  - `arknights_cn` and `arknights_bilibili` keep package-install behavior where their provider contract is verified.
  - `endfield_cn` and `endfield_global` keep folder locate/re-locate behavior because `Endfield.exe` is a verified local identity.
  - HoYoPlay games keep their existing locate and relocate UI.
- Validation commands:
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing nullable/unreachable-code/trim warnings remain elsewhere in the repository.
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Validation: Main Launcher Locate Guard for Custom-Launch Entries

- Added the same no-exe Hypergryph guard to the main launcher page `LocateGameAsync()` path.
- If a known Hypergryph entry has no verified package-install contract and no verified local executable identity, direct locate requests now open `GameLauncherSettingDialog` on the startup/custom executable page instead of showing a folder picker.
- This closes a residual command-path gap after the main button and settings dialog were updated:
  - `arknights_global` and `endfield_bilibili` stay on the custom executable path.
  - `endfield_cn` and `endfield_global` still allow folder locate because `Endfield.exe` is verified local executable evidence.
  - `arknights_cn`, `arknights_bilibili`, and HoYoPlay games keep their package/local locate behavior.
- Cross-check results:
  - Hypergryph GameBiz-only screenshot/background/settings pages do not call HoYo-only provider APIs when `CurrentGameId` is null.
  - Hypergryph local entries are not exposed to account switcher, daily note, battle record, SelfQuery, or HoYo cloud-game UI through `GameFeatureConfig`.
- Validation commands:
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing nullable/unreachable-code/trim warnings remain elsewhere in the repository.
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Validation: Custom-Launch Startup Page and HoYoPlay Game Server Guard

- Updated the startup/custom executable page entry path so entries that require custom launch immediately enable the third-party-tool/custom-executable controls when opened from the main launcher button.
- This makes `配置启动` directly actionable for known Hypergryph entries without a verified package-install contract or verified local executable identity, such as `arknights_global` and `endfield_bilibili`.
- Tightened `GameLauncherPage.InitializeGameServerAsync()` so it captures a non-null local `GameId` before calling HoYoPlay game-info APIs or matching server configs.
- This removes the launcher-page nullable warnings around `CurrentGameId` and keeps GameBiz-only Hypergryph entries from ever reaching the HoYoPlay game-server initialization path if the method is invoked directly or during a state transition.
- Existing behavior is preserved:
  - BH3 global still fetches the base `bh3_global` metadata list, then matches the selected server by the current `GameId.Id`.
  - HoYoPlay games with `CurrentGameId` still initialize their server config as before.
  - Known Hypergryph GameBiz-only entries keep package/feed/account actions gated by registry capability rather than HoYoPlay metadata.
- Validation commands:
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; the earlier `GameLauncherPage.xaml.cs` nullable warnings are gone, while existing Gacha/Overlay/trim warnings remain elsewhere in the repository.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Validation: Launcher Side-Bar Visibility Binding

- Updated the newly added right-side launcher side-bar buttons to use the existing XAML `BoolToVisibilityConverter` for boolean visibility state:
  - `IsOfficialWebsiteVisible`
  - `IsOfficialDownloadVisible`
  - `IsStandaloneHypergryphAnnouncementVisible`
  - `IsSklandCommunityVisible`
- This keeps the Arknights/Endfield public navigation buttons aligned with existing Starward XAML binding conventions and avoids relying on implicit bool-to-visibility behavior.
- No capability matrix behavior changed:
  - public website, official download, standalone announcement, and Skland buttons still use only `Launcher.LaunchUriAsync` or the already-gated public Arknights announcement window.
  - package metadata/install/update/feed/repair/predownload/account/token/red-dot capabilities remain controlled by `HypergryphGameRegistry` and the existing service gates.
- Validation commands:
  - `rg -n "IsOfficialWebsiteVisible|IsOfficialDownloadVisible|IsStandaloneHypergryphAnnouncementVisible|IsSklandCommunityVisible" "src/Starward/Features/GameLauncher/GameLauncherPage.xaml"` verified all four XAML bindings use `BoolToVisibilityConverter`.
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing nullable/MVVM Toolkit/trim warnings remain elsewhere in the repository.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher stage completed successfully with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Validation: Package Uninstall Capability Gate

- Added the same `GameLauncherService.CanInstallGamePackage(gameBiz)` service-layer guard to `GameInstallService.StartUninstallAsync(GameBiz, ...)`.
- Added the matching RPC-side guard to `GameUninstallService.UninstallGameAsync(...)`:
  - HoYoPlay-backed games continue through `LauncherId.FromGameBiz(...)`.
  - Hypergryph GameBiz values can enter RPC package uninstall only when `HypergryphGameRegistry.HasCapability(gameBiz, PackageInstall)` is true.
  - Unknown or local-only Hypergryph values now fail before screenshot backup or recursive directory deletion.
- This aligns direct GameBiz uninstall calls with install/update guards and the launcher settings UI:
  - `arknights_cn` and `arknights_bilibili` can still use package-management uninstall because their package install contract is verified.
  - `arknights_global`, `endfield_cn`, `endfield_global`, and `endfield_bilibili` cannot enter Starward package uninstall through direct service calls.
  - local-only/custom-launch entries can still clear or change local paths through Starward settings behavior; they do not get package uninstall execution.
- Updated `backend/external-package-providers.md` so package capability gates explicitly include uninstall alongside install/update/repair/predownload/package-view paths, including RPC execution paths.
- End-to-end Bilibili Arknights package-path review:
  - `InstallGameDialog` fetches package metadata with `HypergryphGameId.FromGameBiz(GameBiz.arknights_bilibili)`, preserving `channel=2` and `sub_channel=2`.
  - `HypergryphGamePackageConverter.CreateGameId(...)` preserves `GameBiz=arknights_bilibili` in the Starward install task identity.
  - RPC `PrepareHypergryphGamePackageAsync(...)` refetches package metadata using the task `GameBiz`, so execution metadata remains Bilibili-specific.
  - RPC `SetGameConfigIniAsync(...)` resolves `HypergryphGameId.FromGameBiz(context.GameId.GameBiz)` and writes `channel=2` / `sub_channel=2` for `arknights_bilibili` instead of falling through to HoYo-style Bilibili defaults.
- Public provider recheck on 2026-05-27:
  - `GET https://www.arknights.global/api/resource/game-download-link?index=1&size=999` returns `data.rows[0].WinLink=https://play.google.com/pc-store/games/details?id=com.YoStarEN.Arknights&pcampaignid=dev-website-badge-en&sredirect=1`, still a Google Play Games PC store navigation URL rather than Starward-readable package metadata.
  - `GET https://www.arknights.global/api/resource/version` still returns presentation fields such as `versionName`, image/video URLs, and avatars, not package URLs, sizes, MD5s, appcode, channel, sub-channel, or `get_latest` metadata.
  - `GET https://launcher.hypergryph.com/api/game/get_latest?...appcode=GzD1CpaWgmSq1wew&channel=2&sub_channel=2...` still returns Bilibili Arknights package metadata including `version=73.0.0`, `action=1`, split package URLs, sizes, and MD5 values.
  - `POST https://launcher.hypergryph.com/api/proxy/web/batch_proxy` for Bilibili Arknights still does not prove usable launcher feed content; keep `LauncherFeed=false`.
  - Endfield CN/global candidate `get_latest` endpoints still return `action=100`, empty `version`, and `pkg=null`; keep package metadata/install/update/uninstall/feed/repair/predownload disabled.
  - `GET https://ak-webview.hypergryph.com/api/game/bulletinList?target=Windows` still returns public Arknights bulletin data; this continues to support only the public announcement-window entry for CN/Bilibili Arknights.
  - `GET https://zonai.skland.com/web/v1/game` still returns anonymous public community configuration for 明日方舟 and 明日方舟：终末地; it does not prove signed feed/account/player/package capability.
- Validation commands:
  - `rg -n "StartUninstallAsync\\(" "src/Starward" "src/Starward.RPC" "src/Starward.Core"` verified the only UI caller remains `GameLauncherSettingDialog`, while the service method now enforces the package capability gate.
  - `rg -n "install/update/uninstall|package uninstall is not supported|CanInstallGamePackage|HypergryphGameRegistry.HasCapability" ".trellis/spec/backend/external-package-providers.md" "src/Starward/Features/GameInstall/GameInstallService.cs" "src/Starward.RPC/GameInstall/GameUninstallService.cs"` verified the spec, app service guard, and RPC guard are in sync.

## 2026-05-27 Follow-up Validation: URL/CLI GameBiz-Only Start and Playtime

- Fixed the remaining direct entry points that still assumed every start/playtime target had a HoYoPlay `GameId`:
  - `App.xaml.cs` command-line `startgame --biz ...` now keeps HoYoPlay on the existing `GameId` path and routes known Hypergryph GameBiz-only entries through `GameLauncherService.StartGameAsync(GameBiz)`.
  - `UrlProtocolService` now does the same for `starward://startgame/<biz>` and preserves `install_path` for both HoYoPlay and GameBiz-only local starts.
  - `starward://playtime/<biz>` now routes Hypergryph GameBiz-only entries through new `PlayTimeService` GameBiz overloads instead of requiring `GameId.FromGameBiz(...)` to succeed.
- Updated `GameLauncherService.StartGameAsync(GameBiz, string? installPath = null)` so URL-protocol starts can supply a located folder while still falling back to Starward's stored install path or custom executable path.
- Updated `GameLauncherService.StartGameAsync(GameBiz, ...)` playtime handoff so GameBiz-only launches no longer create a temporary HoYo-style `GameId` that could make custom-launch playtime tracking call HoYo config lookup.
- Existing boundaries are unchanged:
  - HoYoPlay games continue using the original `GameId` start/playtime path.
  - `arknights_cn`, `arknights_bilibili`, `endfield_cn`, and `endfield_global` can use verified local executable identities where available.
  - `arknights_global` and `endfield_bilibili` can use custom executable launch/playtime only after the user configures a custom executable path.
  - No package metadata/install/update/feed/repair/predownload/account/token/red-dot capability is enabled by this change.
- Validation commands:
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing Overlay/Gacha/trim warnings remain elsewhere in the repository.
  - `dotnet build "src/Starward.RPC/Starward.RPC.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing Overlay/Gacha/MVVM Toolkit/trim warnings; native launcher stage completed with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Audit: Remaining GameBiz-Only UI Paths

- Re-audited Hypergryph GameBiz-only UI paths after the URL/CLI direct-start fixes.
- Confirmed selector coverage:
  - The top-level Arknights/Endfield game cards choose CN or global by UI language, but each game card still expands known `_cn`, `_global`, and `_bilibili` server entries through `GameBiz.IsKnown()`.
  - `arknights_bilibili` and `endfield_bilibili` are therefore reachable from the selector rather than being hidden by the language-default top-level card.
- Confirmed announcement coverage:
  - `arknights_cn` uses the feed-side in-game-notice button when launcher feed post groups exist.
  - `arknights_bilibili` uses the standalone side-bar announcement button because `LauncherFeed=false` and `AnnouncementWindow=true`.
  - `arknights_global` and all Endfield entries keep `AnnouncementWindow=false`; do not reuse the Arknights WebView without a separate official contract.
- Confirmed background/settings/screenshot local paths:
  - GameBiz-only backgrounds use `BackgroundService.GetCachedBackgroundFile(CurrentGameBiz)` and bundled fallbacks, not HoYoPlay background APIs.
  - GameBiz-only settings enable only Starward-owned launch settings when a verified local executable or configured custom executable exists; they do not write Hypergryph registry/game settings.
  - Screenshot pages create Starward-owned backup folders from the verified executable name or `GameBiz.Value` and call HoYoPlay config only when `CurrentGameId` is non-null.
- Rechecked the potential screenshot-source-directory gap against archived task `05-21-arknights-screenshot-management-basic`:
  - That task explicitly says not to infer an Arknights in-game relative screenshot path.
  - Current behavior of watching only Starward backup folders and user-added external folders for Hypergryph entries is therefore an intentional boundary, not a missing implementation.
- Remaining boundaries after this audit:
  - Do not add automatic in-game screenshot directory probing for Arknights/Endfield without a verified path contract.
  - Do not enable provider package/feed/account/repair/predownload/red-dot capabilities for `arknights_global` or Endfield from public website/launcher-installer evidence.
  - Do not enable Endfield announcement windows until a separate Endfield announcement URL, navigation, and bridge/privacy contract is proven.
- Validation commands:
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `dotnet build "src/Starward.RPC/Starward.RPC.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `./build.ps1 -Architecture x64` passed. Managed publish completed and native launcher build finished with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Check: Goal Continuation Final Re-Audit

- Re-ran the current task through `trellis-continue`, `trellis-before-dev`, and `trellis-check` context.
- Rechecked applicable backend/frontend specs for nullable `GameId`, Hypergryph package capability gates, launcher content, announcement-window privacy boundaries, server badges, static visual fallbacks, and screenshot folder behavior.
- Resolved the remaining screenshot-source-directory question against archived task `05-21-arknights-screenshot-management-basic` and current specs:
  - Hypergryph screenshot pages are intentionally limited to Starward-owned backup folders plus user-selected external folders.
  - Automatic in-game screenshot directory discovery remains a No-Go until a verified local path contract exists.
- Static re-audit found no further implementable code gap under the current official evidence:
  - `arknights_bilibili` keeps verified package metadata/install/update/uninstall and public announcement-window support, but no launcher feed, repair, predownload, account, token bridge, or red-dot support.
  - `arknights_global` remains public website / Google Play Games PC store navigation plus local/custom-launch surfaces; no Starward-readable Windows package metadata is proven.
  - `endfield_cn` and `endfield_global` keep local-only `Endfield.exe` launch/process/settings/screenshot behavior and public website/download navigation; package/feed/account/announcement/repair/predownload remain disabled.
  - `endfield_bilibili` remains selector/settings/screenshot/custom-launch only; no Bilibili PC executable, package, feed, account, or announcement contract is proven.
  - Selector/settings server text badges use `HypergryphGameRegistry.IsKnown(...)` and remain display-only.
  - Endfield bundled artwork remains static fallback only and does not introduce a runtime visual-assets provider.
- Static command review:
  - `rg -n "GameId\\.FromGameBiz\\(|LauncherId\\.FromGameBiz\\(|CurrentGameId!|GetGameNoticeUrl|IsNoticeAlertAsync|GetGameContentAsync|GetLatestGameVersionAsync|StartInstallAsync\\(|StartUpdateAsync\\(|StartRepairAsync\\(|StartPredownloadAsync\\(|StartUninstallAsync\\(" "src/Starward" "src/Starward.RPC" "src/Starward.Core"` found expected HoYoPlay-only call sites behind nullable `CurrentGameId` or provider capability guards.
  - `rg -n "arknights_global|arknights_bilibili|endfield_cn|endfield_global|endfield_bilibili|AnnouncementWindow|LauncherFeed|PackageInstall|CanInstallGamePackage|ShouldConfigureCustomLaunch|CanDirectLaunchGame" "src/Starward" "src/Starward.Core" "src/Starward.RPC"` confirmed the current registry/UI capability matrix.
  - `rg -n "ScreenshotPage|GetGameScreenshotPathAsync|CurrentGameId|CurrentGameBiz|GetGameExeName|GetGameInstallPath|Screenshot\\*|Directory\\.GetDirectories" "src/Starward/Features/Screenshot" "src/Starward/Features/GameFeatureConfig.cs" "src/Starward.RPC/GameInstall/GameUninstallService.cs"` confirmed screenshot pages avoid HoYoPlay config when `CurrentGameId` is null and do not infer Hypergryph in-game source folders.
  - Selector/settings/visual fallback grep confirmed `GameBizIcon`, `GameBizDisplay`, and `BackgroundService` use registry-based server badges and bundled Arknights/Endfield fallback assets only.
- Validation commands:
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors. Existing warnings remain in `RunningGameService` and `GenshinBeyondGachaPage`.
  - `dotnet build "D:/github/Starward/src/Starward.RPC/Starward.RPC.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted the same existing warnings, and native launcher build finished with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Validation: Hypergryph Server Text Badges

- Rechecked the selector/settings UI after adding Arknights Global, Arknights Bilibili, and Endfield variants as reachable GameBiz-only entries.
- Updated `GameBizIcon` to use `HypergryphGameRegistry.IsKnown(...)` as the Hypergryph identity source for server-badge behavior instead of the `HypergryphGameId` compatibility adapter.
- Added stable Hypergryph server text badges:
  - `cn` -> `CN`
  - `global` -> `GL`
  - `bilibili` -> `B`
- Applied the badge consistently to all current `GameBizIcon` render sites:
  - selector header current-game server marker;
  - selector server-list entries;
  - selector pinned-game icon list;
  - launcher settings dialog game header.
- This is display-only UI identity work. It does not enable package/feed/account/announcement/repair/predownload capability for unverified GameBiz values.
- Validation evidence:
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - Static grep confirmed selector/settings badge code and docs use `HypergryphGameRegistry.IsKnown(...)` as the Hypergryph identity source.
  - `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` errors; existing nullable/MVVM Toolkit/trim warnings remain outside this change.
  - `dotnet build "D:/github/Starward/src/Starward.RPC/Starward.RPC.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher build finished with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Validation: Endfield Bundled Visual Fallback

- Added static bundled Endfield fallback assets:
  - `src/Starward/Assets/Image/icon_endfield.jpg`
  - `src/Starward/Assets/Image/thumbnail_endfield.jpg`
  - `src/Starward/Assets/Image/bg_endfield.jpg`
- Source assets:
  - Icon/share image: `https://web.hycdn.cn/endfield/official-v4/_next/static/media/share.dc935341.jpg`
    - Dimensions: 256x256 JPG
    - SHA256: `742C7045B515F655DDCC484AC2C436C986E9468DB51B082B11B399AA4AF07908`
  - Thumbnail/background key visual: `https://web.hycdn.cn/endfield/official-v4/_next/static/media/kv-obt-pc.1d54f26f.jpg`
    - Dimensions: 2780x1795 JPG
    - SHA256: `63DDB5C31832FAE870EE22EBC63639F3D218A0C3536E92D1B3F3634D9960E179`
- Runtime mapping:
  - `BackgroundService.GetFallbackBackgroundImageFileName(...)` maps `GameBiz.endfield` to `bg_endfield.jpg`.
  - `GameBizDisplay` maps known Endfield selector thumbnails to `thumbnail_endfield.jpg`.
  - `GameBizIcon` maps `GameBiz.endfield` to `icon_endfield.jpg`.
  - `GameSettingPage`, `ScreenshotPage`, and `ScreenshotPage2` use `icon_endfield.jpg` for GameBiz-only empty-state artwork.
- Boundaries:
  - This is static bundled UI fallback only.
  - It does not add a Hypergryph/Gryphline dynamic visual-assets provider.
  - It does not enable Endfield package metadata/install/update/uninstall, launcher feed, repair, predownload, account, announcement-window, token bridge, red-dot, or Bilibili-specific executable identity.
- Validation evidence:
  - Image check confirmed `icon_endfield.jpg` is 256x256 JPG, 34026 bytes.
  - Image check confirmed `thumbnail_endfield.jpg` and `bg_endfield.jpg` are 2780x1795 JPG, 1133153 bytes each.
  - `Get-FileHash -Algorithm SHA256` matched the hashes above.
  - Static diff review confirmed the code only maps bundled fallback assets and does not call HoYoPlay background/content services for Endfield GameBiz-only visuals.
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `dotnet build "D:/github/Starward/src/Starward.RPC/Starward.RPC.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `./build.ps1 -Architecture x64` passed. Managed publish emitted existing nullable/MVVM Toolkit/trim warnings, and native launcher build finished with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Check: Goal Continuation Re-Audit

- Re-loaded Trellis context and re-ran the current task through the inline `trellis-before-dev` / `trellis-check` path.
- Re-read the active task artifacts and applicable backend/frontend/shared specs for Hypergryph package gates, launcher content, announcement-window boundaries, local-only settings, and screenshot capture quality.
- Static re-audit found no additional code gap that should be implemented without a new official contract:
  - Bilibili Arknights package/update/install/uninstall execution remains gated by the verified `channel=2` / `sub_channel=2` package identity.
  - Arknights Global remains public website / Google Play Games PC store navigation only; no Starward-readable Windows package metadata was proven.
  - Endfield CN/global keep local-only `Endfield.exe` launch/process/settings/screenshot behavior; package/feed/account/repair/predownload remain disabled.
  - Endfield Bilibili remains custom-launch / selector / settings / screenshot only; no Bilibili PC executable or package contract is proven.
  - Screenshot pages intentionally create Starward-owned backup folders and user-added external folders for Hypergryph entries; they do not infer an in-game screenshot source directory, matching the archived screenshot-management task boundary.
- Static command review:
  - `rg -n "GameId\\.FromGameBiz\\(|LauncherId\\.FromGameBiz\\(|CurrentGameId!|GetGameNoticeUrl|IsNoticeAlertAsync|GetGameContentAsync|GetLatestGameVersionAsync|StartInstallAsync\\(|StartUpdateAsync\\(|StartRepairAsync\\(|StartPredownloadAsync\\(|StartUninstallAsync\\(" "src/Starward" "src/Starward.RPC" "src/Starward.Core"` found expected HoYoPlay-only call sites behind existing `CurrentGameId` / capability guards.
  - `rg -n "arknights_global|arknights_bilibili|endfield_cn|endfield_global|endfield_bilibili|AnnouncementWindow|LauncherFeed|PackageInstall|CanInstallGamePackage|ShouldConfigureCustomLaunch|CanDirectLaunchGame" "src/Starward" "src/Starward.Core" "src/Starward.RPC"` confirmed the current capability matrix and UI state gates.
  - `rg -n "ScreenshotPage|GetGameScreenshotPathAsync|CurrentGameId|CurrentGameBiz|GetGameExeName|GetGameInstallPath" "src/Starward/Features/Screenshot" "src/Starward/Features/GameFeatureConfig.cs"` confirmed screenshot fallback uses `CurrentGameBiz.Value` and only calls HoYoPlay config when `CurrentGameId` is non-null.
- Validation commands:
  - `git diff --check` passed with no whitespace errors; Git reported only expected LF-to-CRLF working-copy warnings.
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `dotnet build "src/Starward.RPC/Starward.RPC.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `./build.ps1 -Architecture x64` passed. Managed publish completed and native launcher build finished with `0` warnings and `0` errors.

## 2026-05-27 Follow-up Recheck: Public Endpoint Evidence

- Re-ran public endpoint probes before closing the broader goal.
- Arknights CN package metadata remains executable:
  - `GET https://launcher.hypergryph.com/api/game/get_latest?...channel=1&sub_channel=1...`
  - Returned `version=73.0.0`, `action=1`, 19 split packs, `total_size=42924890575`, `file_path` present, `game_files_md5` present, first pack MD5 `a365add7232122f341da5b8af1a2f93d`, first pack size `1073741824`.
- Arknights Bilibili package metadata remains executable:
  - `GET https://launcher.hypergryph.com/api/game/get_latest?...channel=2&sub_channel=2...`
  - Returned `version=73.0.0`, `action=1`, 19 split packs, `total_size=43200154960`, `file_path` present, `game_files_md5` present, first pack MD5 `6fe6b1d9ebcd728c69c13735b39ba93b`, first pack size `1073741824`.
- Arknights Bilibili launcher feed remains No-Go:
  - `POST https://launcher.hypergryph.com/api/proxy/web/batch_proxy` with `channel="2"` / `sub_channel="2"` returned three proxy responses, but `banners=[]`, `tabs=[]`, and empty `payment_url`.
  - This still does not prove usable launcher feed content; keep `LauncherFeed=false`.
- Arknights global remains navigation-only:
  - `GET https://www.arknights.global/api/resource/game-download-link?index=1&size=999` still returns the Google Play Games PC store `WinLink`.
  - `GET https://www.arknights.global/api/resource/version` returns presentation fields such as image/video URLs, `versionName=Retracing Our Steps`, and avatars. It still does not expose Windows package URLs, sizes, checksums, appcode/channel metadata, or a `get_latest` equivalent.
- Arknights public announcement WebView remains valid for CN/Bilibili only:
  - `GET https://ak-webview.hypergryph.com/api/game/bulletinList?target=Windows` returned `code=0` and 21 list items.
  - `GET https://ak-webview.hypergryph.com/api/game/bulletinList?target=Windows&sub_channel=2` also returned `code=0` and 21 list items.
  - This supports the existing public announcement-window capability for `arknights_cn` and `arknights_bilibili`; it still does not prove unread/red-dot, account token, or channel-specific launcher feed support.
- Endfield package metadata remains No-Go:
  - CN `get_latest` for `appcode=ek6rnk6llxyBPUdX`, `channel=1`, `sub_channel=1` returned `version=""`, `action=100`, `pkg=null`, `patch=null`, and `pre_patch=null`.
  - Global `get_latest` for `appcode=zePXHT2t4L2tKR4m`, `channel=6`, `sub_channel=6` returned the same `version=""`, `action=100`, `pkg=null`, `patch=null`, and `pre_patch=null` when probed with `curl -k --http1.1`.
  - Current official `game/latest` redirects still resolve to Android APK packages, while `launcher/latest` resolves to Windows launcher installers. These are navigation/download links, not Starward executable package metadata.
- Skland public/community boundary remains unchanged:
  - `GET https://zonai.skland.com/web/v1/game` returns anonymous public configuration including `gameId=1` for 明日方舟 and `gameId=3` for 明日方舟：终末地, with cates, quick accesses, PC links, icons, and backgrounds.
  - `GET https://www.skland.com/game/arknights` and `GET https://www.skland.com/game/endfield` return public HTML and remain suitable external community navigation targets.
  - Anonymous content endpoints such as `/web/v1/bulletins/list`, `/web/v1/rec/index`, and `/web/v1/feed/index` still return `401` / `{"code":10000,"message":"请求异常"}` without official frontend signing context.
  - `/web/v1/auth/refresh` returns a temporary token, but signed content calls still require official frontend signing/device headers. Starward should not emulate or persist this token/sign/device flow.
  - `/api/v1/game/player/binding` still returns `401` / `{"code":10002,"message":"用户未登录"}`.
- Completion implication:
  - No new public endpoint evidence changes the current capability matrix.
  - Implemented capabilities remain limited to verified Bilibili package metadata/install/update/uninstall, shared public Arknights announcement-window support, local-only Endfield CN/global executable handling, public website/download/community navigation, selector/server badges, and static visual fallbacks.
  - Remaining gaps are intentional No-Go boundaries until a separate official contract is proven.

## 2026-05-27 Final Verification: Goal Completion Audit

- Ran `git diff --check` after the final endpoint/documentation recheck.
  - Passed with no whitespace errors.
  - Git only reported expected LF-to-CRLF working-copy warnings.
- Ran static capability and nullable-identity greps:
  - HoYoPlay notice/content/package call sites remain behind `CurrentGameId` or provider capability guards.
  - Hypergryph package/install/update/uninstall paths remain gated by `GameLauncherService.CanInstallGamePackage(...)` and `HypergryphGameRegistry.HasCapability(..., PackageInstall)`.
  - Screenshot pages still avoid HoYoPlay config when `CurrentGameId` is null and do not infer Hypergryph in-game screenshot folders.
- Ran `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal`.
  - Passed with `0` warnings and `0` errors.
- Ran `dotnet build "D:/github/Starward/src/Starward.RPC/Starward.RPC.csproj" -p:Platform=x64 --no-restore -v:minimal`.
  - Passed with `0` warnings and `0` errors.
- Ran `./build.ps1 -Architecture x64`.
  - Managed publish succeeded.
  - Native launcher build succeeded with `0` warnings and `0` errors.
- Goal audit result:
  - `arknights_bilibili`: implemented verified package metadata/install/update/uninstall and shared public announcement-window support; kept launcher feed/repair/predownload/red-dot/account/token bridge disabled.
  - `arknights_global`: implemented public website/store navigation and local/custom-launch surfaces; kept package/feed/account/announcement-window disabled because no Starward-readable Windows contract exists.
  - `endfield_cn` / `endfield_global`: implemented local-only `Endfield.exe` launch/process/settings/screenshot behavior, public website/download navigation, and bundled visual fallbacks; kept package/feed/account/announcement/repair/predownload disabled.
  - `endfield_bilibili`: implemented selector/settings/screenshot/custom-launch surface only; kept executable/package/feed/account/announcement capabilities disabled because no Bilibili PC contract exists.
  - Screenshot source-folder probing, repair, predownload, unread/red-dot, Skland signed content/account APIs, and Endfield announcement windows are explicitly bounded by current No-Go contracts rather than missing implementation.

## 2026-05-28 Follow-up Validation: Announcement Bridge Unknown Callback Hardening

- Trellis check revalidated the Arknights announcement entry against `prd.md`, `design.md`, and `implement.md`.
- Tightened `ArknightsAnnouncementWindow` bridge behavior so unknown `HGSDK.postMessage` callbacks are removed without returning a fake success payload.
- Explicit token/account capabilities remain unimplemented: `getToken`, `getPlayerToken`, and `getPlayerInfo` remove callbacks and return without data.
- Public bridge behavior remains unchanged for the allowed minimal contract:
  - `close` closes the Starward announcement window.
  - `openUrl` sends public `http/https` URLs to the host, where they are opened externally.
- Static checks verified no `callback("{}")`, `miHoYoGameJSSDK`, Cookie, authorization header, device secret, or private signature implementation exists in `ArknightsAnnouncementWindow.xaml.cs`.
- `GameBannerAndPost.xaml.cs` still returns before HoYo alert work when `CurrentGameId is null`; `IsNoticeAlertAsync` and `GameNoticeWindow` remain HoYoPlay-only paths.
- Validation commands:
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with `0` warnings and `0` errors.
  - `git diff --check -- "src/Starward/Features/GameLauncher/ArknightsAnnouncementWindow.xaml.cs" "src/Starward/Features/GameLauncher/GameBannerAndPost.xaml.cs"` passed; Git reported only expected LF-to-CRLF working-copy warnings.
  - `pwsh -NoProfile -ExecutionPolicy Bypass -Command '$out = Join-Path $env:TEMP "StarwardBuildVerify-ArknightsAnnouncement"; $log = Join-Path $env:TEMP "StarwardBuildVerify-ArknightsAnnouncement.log"; & "./build.ps1" -Architecture x64 -Output $out *> $log; ...'` passed with exit code `0` and produced `version.ini` in the temporary output directory. Managed publish emitted existing trim/MVVM Toolkit warnings; native launcher stage completed successfully.
