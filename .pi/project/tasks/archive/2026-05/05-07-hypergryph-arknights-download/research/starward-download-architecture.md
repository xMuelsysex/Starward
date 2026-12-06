# Research: Starward download architecture for Arknights support

- Query: Research Starward's existing miHoYo/HoYoPlay game download framework and identify reusable patterns for adding Arknights download support.
- Scope: internal
- Date: 2026-05-07

## Findings

### Files Found

- `.trellis/workflow.md` - Trellis workflow requires persisted research artifacts and sub-agent context for implementation/check.
- `.pi/project/spec/backend/index.md` - Backend guide index for services, RPC, logging, and error-handling.
- `.pi/project/spec/backend/directory-structure.md` - Documents the split between `src/Starward`, `src/Starward.Core`, and `src/Starward.RPC`.
- `.pi/project/spec/backend/error-handling.md` - Confirms download/RPC failures should be logged or propagated, not silently ignored.
- `.pi/project/spec/backend/logging.md` - Confirms typed `ILogger<T>` and Serilog patterns.
- `.pi/project/spec/frontend/index.md` - Frontend guide index for WinUI pages, controls, lifecycle, and state.
- `.pi/project/spec/frontend/components.md` - Confirms XAML code-behind and `PageBase` lifecycle are normal for feature UI.
- `.pi/project/spec/frontend/state-management.md` - Documents the `GameBiz`/nullable `GameId` contract for non-HoYoPlay games.
- `.pi/project/spec/shared/code-quality.md` - Confirms existing C# patterns, nullability reality, and Windows build caveats.
- `src/Starward.Core/GameBiz.cs` - Defines supported game business identifiers, including `arknights_cn`.
- `src/Starward.Core/HoYoPlay/GameId.cs` - Maps only HoYoPlay-backed games to launcher API game ids; Arknights currently returns `null`.
- `src/Starward.Core/HoYoPlay/LauncherId.cs` - Maps `arknights_cn` to `null`, so HoYoPlay API calls must not be used blindly for Arknights.
- `src/Starward.Core/HoYoPlay/HoYoPlayClient.cs` - Encapsulates HoYoPlay launcher metadata, package, config, branch, and Sophon manifest API calls.
- `src/Starward.Core/HoYoPlay/GameInfo.cs` - HoYoPlay game metadata shape for icon/background/logo/title.
- `src/Starward.Core/HoYoPlay/GameBackground.cs` - Existing launcher background model supports remote poster URLs and custom files.
- `src/Starward.Core/HoYoPlay/GameConfig.cs` - Existing game install config shape, including executable name, install dir, and `DefaultDownloadMode`.
- `src/Starward.Core/HoYoPlay/GamePackage.cs` - Existing compressed-package metadata shape with package URLs, MD5, size, and decompressed size.
- `src/Starward.Core/HoYoPlay/HoYoPlayJsonContext.cs` - Source-generation registration for HoYoPlay JSON models.
- `src/Starward/Features/HoYoPlay/HoYoPlayService.cs` - UI-side cached facade over `HoYoPlayClient`; also downloads version posters into user data.
- `src/Starward/Features/GameFeatureConfig.cs` - Feature gating already enables `GameLauncherPage`, `GameSettingPage`, and `GachaLogPage` for `arknights_cn`.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs` - Launch/install support boundary; currently classifies Arknights as non-HoYoPlay and unsupported for package checks/repair/predownload.
- `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs` - Launcher UI flow; install currently opens download dialog only when `IsHoYoPlayGame` is true.
- `src/Starward/Features/GameLauncher/GameBannerAndPost.xaml.cs` - Launcher banner/news control hides itself when `CurrentGameId` is null.
- `src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs` - HoYoPlay-only install dialog that computes size, validates path, and starts RPC install.
- `src/Starward/Features/GameInstall/GamePackageService.cs` - Main-app package helper for local version, audio language, and predownload completion.
- `src/Starward/Features/GameInstall/GameInstallService.cs` - Main-app gRPC client that starts/syncs install/update/repair tasks in the elevated RPC sidecar.
- `src/Starward.RPC/Program.cs` - Registers RPC `HoYoPlayClient`, `GamePackageService`, `GameInstallService`, and gRPC controllers.
- `src/Starward.RPC/GameInstall/GamePackageService.cs` - RPC package planner that converts launcher metadata into `GameInstallFile` task lists.
- `src/Starward.RPC/GameInstall/GameInstallContext.cs` - Shared install task state object/DTO mapping used by UI and RPC.
- `src/Starward.RPC/GameInstall/GameInstallFile.cs` - Existing normalized file task model; supports compressed packages, chunk files, patches, and single files.

### Code Patterns

- `GameBiz` already has first-class Arknights identity: constants `arknights` and `arknights_cn`, inclusion in `AllGameBizs`, `IsKnown()`, and localized game name mapping exist in `src/Starward.Core/GameBiz.cs:56`, `src/Starward.Core/GameBiz.cs:85`, `src/Starward.Core/GameBiz.cs:113`, and `src/Starward.Core/GameBiz.cs:137`.
- Arknights intentionally lacks a HoYoPlay `GameId`; `GameId.FromGameBiz(...)` falls through to `null`, and `LauncherId.FromGameBiz(...)` returns `null` for `arknights_cn` in `src/Starward.Core/HoYoPlay/GameId.cs:21` and `src/Starward.Core/HoYoPlay/LauncherId.cs:39`.
- The frontend spec explicitly treats `GameBiz` as the required identity and `GameId?` as optional for non-HoYoPlay games; feature gating must use `GameFeatureConfig.FromGameBiz(...)`, not `GameId.FromGameBiz(...)!` (`.pi/project/spec/frontend/state-management.md`).
- `GameFeatureConfig` already routes Arknights to launcher/settings/gacha pages, so download enablement should be added by extending launcher/download capability checks rather than changing selector identity (`src/Starward/Features/GameFeatureConfig.cs:66`, `src/Starward/Features/GameFeatureConfig.cs:104`).
- Main DI registers `HoYoPlayClient`, `HoYoPlayService`, `GameLauncherService`, `GamePackageService`, and `GameInstallService` as singletons; a new Hypergryph/Arknights client/service should follow this registration style if added (`src/Starward/AppConfig.ServiceProvider.cs:58`, `src/Starward/AppConfig.ServiceProvider.cs:60`, `src/Starward/AppConfig.ServiceProvider.cs:62`, `src/Starward/AppConfig.ServiceProvider.cs:63`, `src/Starward/AppConfig.ServiceProvider.cs:91`).
- RPC sidecar separately registers its own HTTP clients and scoped `GamePackageService`, plus singleton `GameInstallService`; any RPC-side Hypergryph package client used for elevated downloads must be registered there too (`src/Starward.RPC/Program.cs:95`, `src/Starward.RPC/Program.cs:105`, `src/Starward.RPC/Program.cs:115`, `src/Starward.RPC/Program.cs:116`).
- `HoYoPlayClient` centralizes API wrapper parsing and throws on bad status/retcode; a Hypergryph client should mirror this typed-client boundary instead of scattering raw URL fetches through UI or RPC (`src/Starward.Core/HoYoPlay/HoYoPlayClient.cs:25`, `src/Starward.Core/HoYoPlay/HoYoPlayClient.cs:67`).
- HoYoPlay URL construction is currently launcher-id-specific and throws for unknown launcher ids, which is a risk if Arknights is force-fit into HoYoPlay methods (`src/Starward.Core/HoYoPlay/HoYoPlayClient.cs:88`).
- Existing metadata calls cover game info/background/content/package/config/branch/channel SDK/deprecated files/WPF package. For Arknights, the minimum equivalent for install appears to be package/config/latest-version metadata plus optional launcher wallpaper (`src/Starward.Core/HoYoPlay/HoYoPlayClient.cs:111`, `src/Starward.Core/HoYoPlay/HoYoPlayClient.cs:126`, `src/Starward.Core/HoYoPlay/HoYoPlayClient.cs:176`, `src/Starward.Core/HoYoPlay/HoYoPlayClient.cs:380`, `src/Starward.Core/HoYoPlay/HoYoPlayClient.cs:481`).
- HoYoPlay background poster support already has a reusable `GameBackground.FromPosterUrl(...)` model if Arknights wallpaper can be represented as a static/remote poster (`src/Starward.Core/HoYoPlay/GameBackground.cs:72`).
- `HoYoPlayService.UpdateGameInfoListAsync(...)` downloads version poster images into `<UserDataFolder>/bg`, uses the original filename, and stores the mapping through `AppConfig.SetVersionPoster(info.GameBiz, name)`; an Arknights wallpaper path can reuse this storage convention or a sibling service method (`src/Starward/Features/HoYoPlay/HoYoPlayService.cs:87`, `src/Starward/Features/HoYoPlay/HoYoPlayService.cs:93`, `src/Starward/Features/HoYoPlay/HoYoPlayService.cs:107`, `src/Starward/Features/HoYoPlay/HoYoPlayService.cs:125`).
- `GameLauncherService.IsHoYoPlayGame(...)` gates current package, repair, and predownload capability. It returns false for Arknights today; `CanCheckGamePackage`, `CanRepairGame`, and `CanPreDownloadGame` also return HoYoPlay-only support (`src/Starward/Features/GameLauncher/GameLauncherService.cs:42`, `src/Starward/Features/GameLauncher/GameLauncherService.cs:56`, `src/Starward/Features/GameLauncher/GameLauncherService.cs:63`, `src/Starward/Features/GameLauncher/GameLauncherService.cs:70`).
- Non-HoYoPlay launcher flow currently falls back to direct third-party tool launch or unsupported install/locate behavior. Arknights download support needs a capability narrower than "HoYoPlay" so the install path can open a download dialog instead of immediately showing unsupported behavior (`src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:283`, `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:355`, `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:515`, `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:561`).
- `InstallGameDialog` assumes `GameId` and `HoYoPlayService` everywhere: loading validates `CurrentGameId`, package fetch calls `GetGameConfigAsync(CurrentGameId)`, and install starts `GameInstallService.StartInstallAsync(CurrentGameId, ...)` (`src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs:48`, `src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs:122`, `src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs:391`).
- UI install size calculation already supports both compressed packages and Sophon chunks. If Hypergryph download metadata can be normalized into `GamePackage`/`GameInstallFile` compressed package metadata, the existing UI/RPC progress machinery can be reused with less UI churn (`src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs:238`, `src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs:244`, `src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs:255`).
- Main-app `GameInstallService` sends a `GameInstallRequest` containing `GameBiz`, `GameId`, install path, operation, audio language, and hard-link path to RPC, then tracks progress by DTO (`src/Starward/Features/GameInstall/GameInstallService.cs:60`, `src/Starward/Features/GameInstall/GameInstallService.cs:239`, `src/Starward/Features/GameInstall/GameInstallService.cs:241`).
- RPC `GamePackageService.PrepareGamePackageAsync(...)` is currently HoYoPlay-only: it fetches `GameConfig`, package/branch metadata, WPF package, channel SDK, and deprecated files using `LauncherId.FromGameId(context.GameId)!` paths (`src/Starward.RPC/GameInstall/GamePackageService.cs:109`, `src/Starward.RPC/GameInstall/GamePackageService.cs:127`, `src/Starward.RPC/GameInstall/GamePackageService.cs:144`, `src/Starward.RPC/GameInstall/GamePackageService.cs:145`).
- RPC file planning is already normalized. `GameInstallFile` can represent compressed package downloads, Sophon chunks/patches, and single files; this is the best extension point for Hypergryph package files (`src/Starward.RPC/GameInstall/GameInstallFile.cs:11`, `src/Starward.RPC/GameInstall/GameInstallFile.cs:51`, `src/Starward.RPC/GameInstall/GameInstallFile.cs:90`, `src/Starward.RPC/GameInstall/GameInstallFile.cs:137`, `src/Starward.RPC/GameInstall/GameInstallFile.cs:168`).
- RPC compressed-package planning adds game and audio packages from `GamePackageResource` to `TaskFiles`; if Hypergryph provides a single installer/zip/7z with MD5/size, mapping it into this shape likely reuses existing download/decompress flow (`src/Starward.RPC/GameInstall/GamePackageService.cs:505`, `src/Starward.RPC/GameInstall/GameInstallFile.cs:51`, `src/Starward.RPC/GameInstall/GameInstallFile.cs:69`).
- Local version detection currently reads `config.ini` `game_version=...`, which may not apply to Arknights. Arknights support needs a separate local-version/source-of-truth decision before update/repair can be enabled (`src/Starward/Features/GameLauncher/GameLauncherService.cs:186`, `src/Starward.RPC/GameInstall/GamePackageService.cs:47`).
- `GameBannerAndPost` hides launcher content when `CurrentGameId` is null, so an Arknights wallpaper should likely be handled by launcher background/poster mechanisms rather than this HoYoPlay-only banner/news control (`src/Starward/Features/GameLauncher/GameBannerAndPost.xaml.cs:39`, `src/Starward/Features/GameLauncher/GameBannerAndPost.xaml.cs:170`).

### Data Flow

1. Game selection stores a required `GameBiz` and optional `GameId?`; Arknights has `GameBiz.arknights_cn` but no HoYoPlay `GameId`.
2. `GameLauncherPage` derives feature/capability state from `CurrentGameBiz`, checks install path, and maps the primary button to install/start/update/resume actions.
3. For HoYoPlay games, `InstallGameDialog` gets package/config metadata from `HoYoPlayService`, computes size, and calls `GameInstallService`.
4. `GameInstallService` starts the elevated RPC sidecar if needed and sends `GameInstallRequest`.
5. RPC `GameInstallService` asks RPC `GamePackageService` to prepare `GameInstallContext.TaskFiles`.
6. RPC `GamePackageService` fetches remote metadata, normalizes it into `GameInstallFile` entries, and the existing downloader/decompressor processes those entries while streaming progress DTOs back to UI.

### Recommended Decomposition

- Add a Core-level Hypergryph/Arknights download metadata client instead of extending `HoYoPlayClient` with non-HoYoPlay URLs. Keep the same typed model + JSON context pattern as `HoYoPlayClient`.
- Add an app-side facade service if launcher UI needs cached Arknights latest version/package/wallpaper metadata. Register it in `AppConfig.ServiceProvider.cs`.
- Add an RPC-side service/client registration if package planning must run in the elevated process. Do not rely on main-app cached metadata for elevated downloads unless the request DTO explicitly carries all required immutable package data.
- Extend capability methods away from `IsHoYoPlayGame` where appropriate, for example "can install/download" can include Arknights while "can predownload/repair/check package" may remain HoYoPlay-only until real Arknights update metadata supports it.
- Keep `GameId?` optional. Do not manufacture fake HoYoPlay launcher ids for Arknights unless all call sites are audited to prevent HoYoPlay API calls.
- Prefer normalizing Arknights package files into `GameInstallFile`/compressed-package flow if the official package format is archive-like. This reuses progress, pause/resume, verification, and elevated file writes.
- Treat update/repair as a second step unless Hypergryph metadata exposes reliable local version, latest version, patch, checksum, and install manifest information. Initial support can be install/download plus wallpaper if requirements allow.
- Keep wallpaper support aligned with existing `<UserDataFolder>/bg` + `AppConfig.SetVersionPoster(gameBiz, fileName)` behavior unless a product decision introduces a separate Arknights gallery/background source.

### Risk Areas

- Null-forgiving HoYoPlay calls (`LauncherId.FromGameId(gameId)!`) will fail for Arknights. Add explicit `GameBiz`-based branches before reaching those calls.
- `InstallGameDialog` is currently `GameId`-centric. Making it accept Arknights may require either a generic install dialog contract or an Arknights-specific dialog to avoid brittle nullable checks.
- RPC package planning assumes HoYoPlay `GameConfig`, WPF package, channel SDK, deprecated file config, Sophon branch, and `config.ini` version behavior. Arknights should avoid those paths unless compatibility is proven.
- Local version detection via `config.ini` is HoYoPlay-specific. Incorrect reuse could mark Arknights as unfinished/resume/update incorrectly.
- `GameLauncherPage` already has non-HoYoPlay logic for direct third-party tool launching and unsupported feature toasts. Download support must update that flow coherently so "Install Game" does not still route to locate-only behavior.
- External Hypergryph endpoints/package schema were not verified in this pass; implementers should research and persist endpoint/schema details before coding network models.

### Related Specs

- `.pi/project/spec/backend/directory-structure.md` - Service registration, feature folders, and RPC sidecar layout.
- `.pi/project/spec/backend/error-handling.md` - Download/RPC/network failure handling.
- `.pi/project/spec/backend/logging.md` - Typed logger and process-level logging expectations.
- `.pi/project/spec/frontend/components.md` - WinUI code-behind and lifecycle patterns.
- `.pi/project/spec/frontend/state-management.md` - Required `GameBiz`, optional `GameId?`, and non-HoYoPlay game support contract.
- `.pi/project/spec/shared/code-quality.md` - Existing C# style, nullability exceptions, and verification expectations.

### External References

- None consulted. This artifact covers internal architecture only.

## Caveats / Not Found

- `python3 ./.trellis/scripts/task.py current --source` returned `Current task: (none)` / `Source: none`; this file was written to the explicit task directory provided by the request.
- No `prd.md` was present under `.pi/project/tasks/05-07-hypergryph-arknights-download/` at research time.
- `implement.jsonl` and `check.jsonl` still contain only the seed `_example` entry; they have not yet been curated with spec/research references.
- External Hypergryph launcher/download API shape, package checksums, install format, latest-version source, and wallpaper source are not verified here.
- Child task directories listed in `task.json` were not inspected because this research request specified the parent task output path and Starward download architecture topic.
