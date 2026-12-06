# Add Hypergryph launcher wallpaper and Arknights download

## Goal

Bring Starward's Arknights launcher experience closer to Hypergryph's official launcher: first replace the Arknights launcher wallpaper with the official visual, then add Arknights install/update download support by reusing the existing Starward game install UX, RPC progress, and package preparation patterns where they fit.

## What I already know

* User provided local official launcher path: `D:\Hypergryph Launcher` (`/mnt/d/Hypergryph Launcher` in this environment).
* Starward already has Arknights as `GameBiz.arknights_cn` and currently exposes launcher, settings, and gacha pages.
* Existing Arknights assets live under `src/Starward/Assets/Image/`: `bg_arknights.png`, `thumbnail_arknights.jpg`, `icon_arknights.jpg`.
* Arknights is currently treated as a non-HoYoPlay game:
  * `GameLauncherService.IsHoYoPlayGame()` returns false because `GameId.FromGameBiz(GameBiz.arknights_cn)` returns null.
  * `CanCheckGamePackage`, `CanRepairGame`, and `CanPreDownloadGame` are currently HoYoPlay-only.
  * When unsupported, `GameLauncher_ArknightsUnsupportedFeatures` is shown.
* The official Hypergryph launcher Web package uses:
  * `qrc:///web/theme/<theme>/default_background.webp` as bundled fallback in native mode.
  * `https://launcher.hypergryph.com/api/proxy/web/batch_proxy` with `get_main_bg_image` to fetch online main background image URLs.
  * `theme_arknights` CSS variables for Arknights theme color.
* Existing Starward download stack already has a split UI/RPC architecture:
  * UI service and page under `src/Starward/Features/GameLauncher` and `src/Starward/Features/GameInstall`.
  * gRPC sidecar under `src/Starward.RPC/GameInstall`.
  * HoYoPlay models/client under `src/Starward.Core/HoYoPlay`.

## Assumptions

* The official Arknights wallpaper should be sourced from Hypergryph launcher assets or the official launcher API rather than from fan art or a manually chosen image.
* Download support should keep Starward's existing install task UX: install/update state, pause/resume/stop, progress, and RPC sidecar execution.
* Arknights does not need to masquerade as a HoYoPlay game; a provider-specific package metadata layer is preferable if Hypergryph's package format differs.
* Repair and predownload may require additional Hypergryph metadata and should be scoped explicitly.

## Requirements

* Replace the Arknights launcher background with the current official Hypergryph launcher wallpaper.
* Keep the Arknights thumbnail consistent with the updated background when the selector or launcher preview depends on it.
* Resolve a durable official source for Arknights latest package/version metadata before implementing download behavior.
* Add Arknights package metadata retrieval for current official PC package/version after the durable source is identified.
* Enable install/update entry points for `GameBiz.arknights_cn` using the existing Starward install task UI and RPC progress model.
* Preserve existing HoYoPlay game behavior.
* Preserve existing third-party-tool direct launch fallback unless a native Arknights game executable path is available.
* Add clear logging and error handling for Hypergryph metadata/download failures.

## Acceptance Criteria

* [ ] Starward's Arknights launcher background visually matches the official Hypergryph launcher Arknights background.
* [ ] Arknights install state can show `InstallGame` when no install path is configured.
* [ ] Arknights can start a download task through the existing install dialog/start button flow.
* [ ] Download progress, pause/resume/stop, and completion state use the same visible task model as existing game downloads.
* [ ] Installed Arknights can be located and launched from Starward after package installation.
* [ ] HoYoPlay install/update/predownload flows remain unchanged.
* [ ] Lint/type-check/build validation passes.

## Definition of Done

* Tests added or updated where practical for metadata parsing/package preparation.
* Lint/type-check/build validation passes.
* Research notes are persisted under `research/`.
* Specs are updated if implementation discovers a durable Starward convention.
* Rollback is simple: static asset replacement and provider-specific code can be reverted without changing HoYoPlay behavior.

## Subtasks

* `05-07-hypergryph-package-metadata-endpoint` — resolve the durable official endpoint/schema for latest Arknights package metadata.
* `05-07-arknights-official-wallpaper` — update Starward's Arknights visual assets to match Hypergryph's official launcher.
* `05-07-arknights-hypergryph-download` — add Arknights package metadata and install/update support through Starward's existing download framework.

## Research References

* `research/hypergryph-launcher-assets-api.md` — official wallpaper API and initial package metadata evidence.
* `research/hypergryph-package-endpoint-reverification.md` — current verification of the official latest-package endpoint and schema.
* `research/starward-download-architecture.md` — existing Starward download flow and reuse points for a provider-specific Arknights implementation.

## Technical Approach

Use a two-step implementation path:

1. Static asset parity first: identify the official Arknights launcher background, convert/copy it into Starward's existing asset shape, and update thumbnail if needed.
2. Endpoint resolution second: use the verified official `launcher.hypergryph.com/api/game/get_latest` latest-version/package metadata source rather than hard-coding package URLs observed in logs.
3. Download support third: add Hypergryph-specific metadata/package preparation behind a small provider boundary while reusing the existing GameLauncherPage, install dialog, gRPC task progress, and download worker mechanics.

## Decision (ADR-lite)

**Context**: Arknights is not a HoYoPlay game but should use the same Starward user-facing install/update experience.

**Decision**: Treat Hypergryph package discovery as provider-specific input and reuse the existing install task orchestration/output model instead of forcing Arknights into HoYoPlay identifiers.

**Consequences**: This keeps HoYoPlay behavior stable and limits Arknights-specific logic, but implementation must map Hypergryph package metadata into the existing task file/progress abstractions carefully.

## Out of Scope

* Global/non-CN Arknights distribution support unless discovered as trivial in official metadata.
* Account login, launcher announcements, payment URLs, or Hypergryph web UI parity beyond the requested wallpaper.
* Full launcher replacement or embedding Hypergryph's Web UI.
* Repair and predownload unless confirmed for MVP.
* Hard-coding the current package CDN URLs as a permanent implementation source.

## Open Questions

* Should the first download MVP stop at install/update with full split-package metadata, or also include repair/predownload after separate patch/file-verification research?

## Technical Notes

* Official launcher local path inspected: `/mnt/d/Hypergryph Launcher`.
* AppData launcher cache paths discovered:
  * `/mnt/c/Users/Muelsyse/AppData/LocalLow/Hypergryph/33a0a6296a20400d503c59ac0fd6341e/config/config_cache`
  * `/mnt/c/Users/Muelsyse/AppData/Roaming/Hypergryph/33a0a6296a20400d503c59ac0fd6341e/icon/arknights.ico`
* Official Web package inspected: `/mnt/d/Hypergryph Launcher/1.3.1/res/web/index.b79717.js`.
* Existing Starward reference files include:
  * `src/Starward/Features/GameLauncher/GameLauncherService.cs`
  * `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs`
  * `src/Starward/Features/GameInstall/GameInstallService.cs`
  * `src/Starward.RPC/GameInstall/GamePackageService.cs`
  * `src/Starward.RPC/GameInstall/GameInstallService.cs`
  * `src/Starward.Core/GameBiz.cs`
  * `src/Starward.Core/HoYoPlay/GameId.cs`
