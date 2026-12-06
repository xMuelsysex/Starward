# Research: Hypergryph launcher assets and Arknights download metadata

- Query: Research Hypergryph Launcher local files and network/API clues for Arknights official launcher wallpaper and game package/download metadata.
- Scope: mixed
- Date: 2026-05-07

## Findings

### Files found

- `.pi/project/tasks/05-07-hypergryph-arknights-download/task.json` - parent task metadata; title is "Add Hypergryph launcher wallpaper and Arknights download" and child tasks are `05-07-arknights-official-wallpaper` and `05-07-arknights-hypergryph-download`.
- `/mnt/d/Hypergryph Launcher/1.3.1/Launcher.exe` - launcher bootstrap executable, versioned with the installed launcher directory.
- `/mnt/d/Hypergryph Launcher/1.3.1/Games.exe` - main Qt/WebEngine launcher process; strings contain game/download state names, config keys, and Arknights asset names.
- `/mnt/d/Hypergryph Launcher/1.3.1/hgdownloadsdk.dll` - native download SDK used by `Games.exe`; strings show `--hgdownloadsdk-use-proxy`.
- `/mnt/d/Hypergryph Launcher/1.3.1/res/web/index.html` - embedded web shell; loads `qrc:///web/js/qwebchannel.js` and `index.b79717.js`.
- `/mnt/d/Hypergryph Launcher/1.3.1/res/web/version.json` - embedded web version metadata: `version` is `0.2.11`, `env` is `prod`, `region` is `cn`.
- `/mnt/d/Hypergryph Launcher/1.3.1/res/web/index.b79717.js` - minified React launcher UI; contains the public launcher asset endpoint and Qt WebChannel bridge logic.
- `/mnt/d/Hypergryph Launcher/Cache/Config/Config` and `/mnt/c/Users/Muelsyse/AppData/LocalLow/Hypergryph/33a0a6296a20400d503c59ac0fd6341e/config/config_cache` - binary/encrypted config blobs; not readable as JSON or SQLite.
- `/mnt/d/Hypergryph Launcher/1.3.1/eld_Games.db` - binary/encrypted data file; Python `sqlite3` reports "file is not a database".
- `/mnt/c/Users/Muelsyse/AppData/LocalLow/Hypergryph/33a0a6296a20400d503c59ac0fd6341e/logs/games.log` - most useful local evidence; includes launcher config, web zip URL, game list, and latest Arknights package metadata.
- `/mnt/c/Users/Muelsyse/AppData/Roaming/Hypergryph/33a0a6296a20400d503c59ac0fd6341e/icon/arknights.ico` - cached official Arknights icon.

### Hypergryph launcher identifiers

- `games.log:3` maps Arknights to:
  - project/game name: `arknights`
  - app code: `GzD1CpaWgmSq1wew`
  - channel: `1`
  - sub_channel: `1`
  - region: `cn`
  - theme: `arknights`
  - game dir name: `Arknights`
  - game UUID: `b77c220c33d1428bb253d87d88440297`
- `games.log:267` confirms the launcher exposes all games to the web UI through Qt messages, with Arknights carrying the same app code/channel/sub-channel/region/theme/UUID fields.

### Official launcher wallpaper and content API

- The embedded web UI uses Qt WebChannel for native launcher events; `index.b79717.js:1` contains `QWebChannel(qt.webChannelTransport, ...)`, `HGJsBridge`, and `SendMsgToNative`.
- The web UI calls public launcher content through `https://launcher.hypergryph.com` plus path `/api/proxy/web/batch_proxy`; this is visible in `index.b79717.js:1`.
- `index.b79717.js:1` constructs batch proxy requests with these kinds:
  - `get_sidebar`
  - `get_single_ent`
  - `get_main_bg_image`
  - `get_banner`
  - `get_announcement`
  - `get_url_config`
- Verified public request on 2026-05-07:
  - POST `https://launcher.hypergryph.com/api/proxy/web/batch_proxy`
  - JSON request fields must use string values for `channel` and `sub_channel`; numeric values return `400 CODEC`.
  - Minimal Arknights payload:

```json
{
  "proxy_reqs": [
    {
      "kind": "get_main_bg_image",
      "get_main_bg_image_req": {
        "appcode": "GzD1CpaWgmSq1wew",
        "language": "zh-cn",
        "channel": "1",
        "sub_channel": "1",
        "platform": "Windows",
        "source": "launcher"
      }
    }
  ]
}
```

- Verified response includes official launcher main background:
  - URL: `https://hg-utils-public.hycdn.cn/hg-utils/prod/eppcsuwqpaueijqk/GzD1CpaWgmSq1wew/3f/c0/3fc07ab0493128a589c08259121d5126.webp`
  - MD5: `e224d2ec837b335c52417267fd5b2f43`
  - `video_url` was empty.
- Verified `get_banner` response includes two current banner images, both under `https://hg-utils-public.hycdn.cn/hg-utils/prod/eppcsuwqpaueijqk/GzD1CpaWgmSq1wew/...`.
- Verified `get_single_ent` response includes `version_url`, `button_url`, and `button_hover_url` webp assets.
- `games.log:190-192` shows launcher web update metadata from the native process: web version `0.2.11`, CDN `https://launcher.hycdn.cn/launcher_web/hg/prod/0.2.11_edghnKWZ/build.zip`.

### Arknights game download metadata

> 2026-05-12 update: the durable endpoint below was re-verified and is now the preferred latest-package source. Earlier "not found" caveats in this 2026-05-07 research section are superseded by the 2026-05-12 re-verification section.

- Verified durable latest-package request on 2026-05-07:
  - GET `https://launcher.hypergryph.com/api/game/get_latest?version=&appcode=GzD1CpaWgmSq1wew&channel=1&sub_channel=1&device_id=&hg_appcode=abYeZZ16BPluCFyT&hg_sub_channel=1&is_sdd=true`
  - The response is direct JSON rather than a `retcode/data` wrapper.
  - Current response version is `73.0.0`, `action` is `1`, `launcher_action` is `0`.
  - `pkg.packs[]` contains split zip package URLs, MD5 hashes, and `package_size` string values.
  - `pkg.total_size` is the installed/decompressed footprint string; current value is `42924890575`.
  - `pkg.file_path` points to the remote game file manifest and `pkg.game_files_md5` is the manifest MD5.
  - `patch` is currently `null`, so the MVP should use full split-package install/update instead of assuming a patch schema.
- `games.log:211` contains `m_lastestGameInfo` for Arknights version `73.0.0`.
- Parsed package summary from `games.log:211`:
  - version: `73.0.0`
  - action: `1`
  - launcher_action: `0`
  - total_size: `42924890575`
  - file manifest URL: `https://ak.hycdn.cn/GzD1CpaWgmSq1wew/73.0/update/1/1/Windows/73.0.0_nY2KT0DHiqw8AtEt/files`
  - file manifest MD5: `cfe27e067ccd6406973872e17868a138`
  - pack count: `19`
  - pack URL pattern: `https://ak.hycdn.cn/GzD1CpaWgmSq1wew/73.0/update/1/1/Windows/73.0.0_nY2KT0DHiqw8AtEt/packs/production_073-73.0.0-4e297f09ed3-36-HG.zip.###`
  - first 18 packs are `1073741824` bytes each; final pack `.019` is `143083375` bytes.
- `games.log:188-211` shows native request flow as typed request IDs rather than public paths:
  - request type 5 gets web zip info.
  - request type 6 gets protocol/launcher/game version data.
  - parser labels include `ParseLatestGameJson`, `ParseLaucherInfoJson`, `ParseLastestStopServiceGameInfoJson`, and `OnLastestGameDownloadableInfoChanged`.
- `Games.exe` strings include `config_server_url`, `game_files`, `version`, `version_detail`, `game_dir_name`, `disable_download`, `GFConfigDownloadFailed`, `GetLatestGameResult`, `GetLatestLauncherResult`, and many native game download state/event names. This confirms the native process owns download metadata retrieval and install/repair flow.
- No direct public "latest game" endpoint path was recovered from the minified web JS or executable strings. The path may be hidden behind encrypted config/native code or generated from the encrypted config blobs.

### Starward code patterns

- `src/Starward.Core/GameBiz.cs:56-57` defines `arknights` and `arknights_cn`.
- `src/Starward.Core/GameBiz.cs:64-86` includes `arknights_cn` in `AllGameBizs`.
- `src/Starward.Core/GameBiz.cs:108-114` treats `arknights_cn` as a supported game biz.
- `src/Starward.Core/GameBiz.cs:128-138` maps the Arknights game family to the localized display name.
- `src/Starward.Core/HoYoPlay/LauncherId.cs:39-52` explicitly maps `GameBiz.arknights_cn` to `null`, so existing HoYoPlay APIs cannot be reused directly for Arknights.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs:42-52` distinguishes HoYoPlay games from Arknights.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs:56-86` disables package check/repair/pre-download for non-HoYoPlay games and returns an Arknights unsupported-feature message.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs:186-214` reads local game version from `config.ini` with `game_version=(.+)`; this can work for Arknights only if its PC install writes the same key.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs:223-247` gets latest versions through `HoYoPlayService`, so an Arknights-specific latest-version/package service would need a separate path.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs:276-290` does not return an Arknights executable name, so direct launch remains unavailable unless added separately.
- `src/Starward/Features/HoYoPlay/HoYoPlayService.cs:93-138` already downloads and caches launcher background images under `AppConfig.UserDataFolder/bg`; an Arknights official wallpaper implementation should reuse this cache shape where practical.
- `src/Starward/Features/HoYoPlay/HoYoPlayService.cs:159-168` caches launcher content for one minute. Arknights content API responses should use similarly short memory caching.
- `src/Starward/Features/GameLauncher/GameBannerAndPost.xaml.cs:170-192` currently loads banner/post content through `HoYoPlayService.GetGameContentAsync(CurrentGameId)`. Since Arknights has no `GameId`, a direct Arknights content branch or a generic content abstraction is needed.

### Implementation implications

- Official wallpaper is feasible without reverse engineering native encrypted config:
  - Add a Hypergryph launcher content client/service for `launcher.hypergryph.com/api/proxy/web/batch_proxy`.
  - Use app code `GzD1CpaWgmSq1wew`, channel/sub-channel `"1"`, region `cn`, platform `Windows`, source `launcher`.
  - Persist/cache the returned `main_bg_image.url` similarly to current HoYoPlay background cache.
  - Validate with the returned MD5 if Starward's existing download helper pattern supports it; otherwise log MD5 mismatch checks as future work.
- Full official Arknights download support needs more than the public content proxy:
  - The package metadata shape is known from logs and can be modeled.
  - The latest package endpoint was re-verified on 2026-05-12; use `https://launcher.hypergryph.com/api/game/get_latest` at runtime rather than pinning package URLs.
- Existing Starward gates currently mark Arknights package check/repair/pre-download unsupported. An implementer must intentionally update `CanCheckGamePackage`, `CanRepairGame`, `CanPreDownloadGame`, latest-version logic, and package download paths only after the package metadata endpoint is durable.

## Caveats / Not Found

- `python3 ./.trellis/scripts/task.py current --source` returned no active task. This research used the explicitly supplied task path `.pi/project/tasks/05-07-hypergryph-arknights-download/`.
- `.pi/project/tasks/05-07-hypergryph-arknights-download/prd.md` did not exist at the time of the initial 2026-05-07 research; it now exists and references the re-verified endpoint research.
- Hypergryph config/cache files and `eld_Games.db` appear encrypted or proprietary binary; they were not decoded.
- The public batch proxy gives launcher presentation assets but not game package metadata.
- The initial 2026-05-07 uncertainty about the latest package endpoint is superseded by the 2026-05-12 direct verification of `https://launcher.hypergryph.com/api/game/get_latest`.
- Local logs include machine/device identifiers on nearby lines; this research intentionally records only app/game identifiers needed for implementation.
- Package metadata observed on 2026-05-07 is time-sensitive and should not be hard-coded as a permanent source of truth.

## External references

- `https://launcher.hypergryph.com/api/proxy/web/batch_proxy` - verified public launcher web content proxy for Arknights presentation assets.
- `https://hg-utils-public.hycdn.cn/...` - verified CDN host for launcher main background, banners, and single-entry assets.
- `https://ak.hycdn.cn/...` - verified CDN host for Arknights PC package manifest and split packs as logged by the official launcher.
- Embedded launcher web version: `0.2.11` from `/mnt/d/Hypergryph Launcher/1.3.1/res/web/version.json`.
- Native launcher version: `1.3.1.1321` from `/mnt/c/Users/Muelsyse/AppData/LocalLow/Hypergryph/33a0a6296a20400d503c59ac0fd6341e/logs/games.log`.

## Related specs

- `.pi/project/spec/backend/index.md` - C# service, logging, and backend guidance entry point.
- `.pi/project/spec/shared/code-quality.md` - follow existing Starward C# patterns, reuse services, and log user-visible failures.
- `.pi/project/spec/guides/cross-layer-thinking-guide.md` - relevant because this task spans launcher UI, service/API client, cache/config, and download behavior.
- `.pi/project/spec/guides/pre-implementation-checklist.md` - relevant before adding a new Arknights-specific client/service or shared constants.

## 2026-05-12 Re-verification

- Query: Re-verify the official Hypergryph Arknights PC latest-package/download endpoint from current local launcher evidence and the current Starward implementation.
- Scope: mixed
- Date: 2026-05-12

### Findings

#### Files found

- `D:/Hypergryph Launcher/1.3.1/res/web/version.json` - embedded official launcher web package metadata; version remains `0.2.11`, `env` is `prod`, `region` is `cn`.
- `D:/Hypergryph Launcher/1.3.1/res/web/index.b79717.js` - embedded official launcher web UI; still uses `https://launcher.hypergryph.com` as fetch origin and `batch_proxy` for presentation assets.
- `src/Starward.Core/Hypergryph/HypergryphClient.cs` - current Starward Hypergryph client uses the official `api/game/get_latest` endpoint with the Arknights app code and launcher app code.
- `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs` - current Starward model maps response fields into `GamePackage` compressed package files.
- `src/Starward.Core/Hypergryph/HypergryphJsonContext.cs` - source-generated JSON context includes `HypergryphLatestGameInfo`.
- `src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs` - install dialog fetches Hypergryph latest package metadata for Arknights before computing package size.
- `src/Starward.RPC/GameInstall/GamePackageService.cs` - RPC package planner has an Arknights branch that converts Hypergryph metadata into `GameInstallFile.FromGamePackageResource`.

#### Endpoint

Verified successfully on 2026-05-12:

```text
GET https://launcher.hypergryph.com/api/game/get_latest?version=&appcode=GzD1CpaWgmSq1wew&channel=1&sub_channel=1&device_id=&hg_appcode=abYeZZ16BPluCFyT&hg_sub_channel=1&is_sdd=true
```

Observed response summary:

- HTTP status: `200`
- `action`: `1`
- `launcher_action`: `0`
- `state`: `0`
- `version`: `73.0.0`
- `request_version`: empty string for fresh/latest query
- `pkg.packs`: 19 split packages
- `pkg.total_size`: `42924890575`
- `pkg.file_path`: `https://ak.hycdn.cn/GzD1CpaWgmSq1wew/73.0/update/1/1/Windows/73.0.0_nY2KT0DHiqw8AtEt/files`
- `pkg.game_files_md5`: `cfe27e067ccd6406973872e17868a138`
- `patch`: `null`

Parameter probes on 2026-05-12:

- `device_id=` works and omitting `device_id` also works.
- Empty `version=`, omitted `version`, and omitted `is_sdd` all returned the latest full package payload.
- `version=73.0.0` returned `action=0`, `version=73.0.0`, and no packs, which matches an already-current request.
- Omitting `hg_appcode` returned the same latest full package payload in this probe, but the current Starward code keeps it because official launcher logs and prior research observed it in the durable request.

Recommended stable request shape for Starward:

- Keep `appcode=GzD1CpaWgmSq1wew`.
- Keep `channel=1` and `sub_channel=1`.
- Keep `hg_appcode=abYeZZ16BPluCFyT` and `hg_sub_channel=1` for parity with official launcher traffic.
- Keep `is_sdd=true` for parity with current implementation and official request shape.
- Use empty or omitted `version` when fetching the latest install package.
- Pass a known local version only when checking whether update packs exist; current observed response for latest local version has `action=0` and no packs.
- Do not send a real device id; empty or omitted `device_id` is sufficient for latest package metadata.

#### Response schema fields needed by Starward

- `HypergryphLatestGameInfo.Action` from JSON `action` - indicates whether there is downloadable content; current model stores it but install code only validates packs.
- `HypergryphLatestGameInfo.Version` from JSON `version` - maps to Starward latest version and `GamePackage.Main.Major.Version`.
- `HypergryphLatestGameInfo.Package` from JSON `pkg` - required; current client rejects missing or empty `pkg.packs`.
- `HypergryphGamePackage.Packs` from JSON `pkg.packs` - each pack contributes a compressed package download file.
- `HypergryphGamePackage.TotalSize` from JSON `pkg.total_size` - parsed from a JSON string; converter stores it as the first pack's `DecompressedSize` so existing install size UI has the decompressed footprint.
- `HypergryphGamePackage.FilePath` from JSON `pkg.file_path` - preserved as `GamePackageResource.ResListUrl`; current install path does not yet use the manifest for repair.
- `HypergryphGamePackage.GameFilesMD5` from JSON `pkg.game_files_md5` - modeled for evidence/integrity context but not currently used by the converter.
- `HypergryphGamePackagePack.Url` from JSON `url` - CDN split package URL.
- `HypergryphGamePackagePack.MD5` from JSON `md5` - per-pack checksum.
- `HypergryphGamePackagePack.PackageSize` from JSON `package_size` - parsed from a JSON string and used as compressed download size.
- `patch` - currently `null`; do not assume patch schema until a non-null response is captured.
- `state` and `launcher_action` - observed as top-level status fields; current Starward model records them but does not use them for install gating.

#### Code patterns

- `src/Starward.Core/Hypergryph/HypergryphClient.cs:11` defines the synthetic Arknights install `GameId` as `arknights`.
- `src/Starward.Core/Hypergryph/HypergryphClient.cs:13` defines the Arknights app code `GzD1CpaWgmSq1wew`.
- `src/Starward.Core/Hypergryph/HypergryphClient.cs:15` defines the Hypergryph launcher app code `abYeZZ16BPluCFyT`.
- `src/Starward.Core/Hypergryph/HypergryphClient.cs:26` exposes `GetLatestArknightsGameAsync`.
- `src/Starward.Core/Hypergryph/HypergryphClient.cs:28` constructs the verified `api/game/get_latest` URL.
- `src/Starward.Core/Hypergryph/HypergryphClient.cs:31` parses with `HypergryphJsonContext.Default`.
- `src/Starward.Core/Hypergryph/HypergryphClient.cs:32` validates non-empty `version` and non-empty `pkg.packs`.
- `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs:39` and `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs:61` use `JsonNumberHandling.AllowReadingFromString` for string numeric fields.
- `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs:78` converts Hypergryph latest metadata into the existing HoYoPlay `GamePackage` shape.
- `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs:88` stores decompressed total size on the first split package only.
- `src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs:135` branches to Hypergryph metadata for Arknights.
- `src/Starward.RPC/GameInstall/GamePackageService.cs:119` routes Arknights package preparation away from HoYoPlay-specific API calls.
- `src/Starward.RPC/GameInstall/GamePackageService.cs:207` refetches latest Hypergryph metadata in the elevated RPC process.
- `src/Starward.RPC/GameInstall/GamePackageService.cs:211` sets `GameInstallDownloadMode.CompressedPackage`.
- `src/Starward.RPC/GameInstall/GameInstallService.cs:814` writes Arknights `channel=1` and `sub_channel=1` into generated install config.

#### External references

- `https://launcher.hypergryph.com/api/game/get_latest` - verified current official launcher latest-package endpoint for Arknights PC metadata.
- `https://ak.hycdn.cn/...` - verified current CDN host for Arknights PC split packages and file manifest returned by `get_latest`.
- `https://launcher.hypergryph.com/api/proxy/web/batch_proxy` - still the official launcher presentation/content batch endpoint; it is separate from package metadata.
- Embedded official launcher web package: `D:/Hypergryph Launcher/1.3.1/res/web/version.json`, version `0.2.11`, `env=prod`, `region=cn`.

#### Related specs

- `.pi/project/spec/backend/index.md` - Starward backend is C#/.NET services; Hypergryph metadata belongs behind a typed service/client boundary.
- `.pi/project/spec/backend/error-handling.md` - network/package failures should be logged or propagated for user-visible install operations.
- `.pi/project/spec/backend/logging.md` - use typed `ILogger<T>` patterns in services.
- `.pi/project/spec/shared/code-quality.md` - follow nearby C# service and JSON source-generation patterns.

### Caveats / Not Found

- The 2026-05-07 caveat that the durable latest-package endpoint was not found is now superseded by the 2026-05-12 direct verification above.
- No sensitive or device-specific data is required for latest package metadata in current tests: `device_id` can be empty or omitted, and no account token/cookie is needed.
- The endpoint and CDN payload are time-sensitive. Do not hard-code returned `73.0.0` package URLs as static release data; fetch current metadata at runtime.
- `patch` is still `null` for the currently observed latest query. Repair/predownload/update-patch behavior remains unverified until a non-null patch response is captured.
- `grill-me` was not needed for this pass because the answer was discoverable from local launcher evidence, current Starward code, and direct endpoint verification rather than requiring a design interview.
