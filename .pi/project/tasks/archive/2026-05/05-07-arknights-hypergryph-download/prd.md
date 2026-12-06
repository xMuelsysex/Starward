# Arknights Hypergryph download support

## Goal

Implement Arknights install/update download support in Starward by reusing the existing game install UI, gRPC sidecar, and progress model while adding Hypergryph-specific package metadata handling.

## Requirements

* Use the `05-07-hypergryph-package-metadata-endpoint` result: the official latest-version/package metadata source is `https://launcher.hypergryph.com/api/game/get_latest`.
* Discover and consume the official Hypergryph Arknights PC package/version metadata.
* Add a Hypergryph/Arknights package metadata client or service with clear separation from HoYoPlay-specific models.
* Map Hypergryph package metadata into Starward install task files or a compatible provider-specific download path.
* Enable Arknights install/update state checks in `GameLauncherService` / `GameLauncherPage`.
* Reuse existing install dialog, task progress, pause/resume/stop, and completion state where practical.
* Preserve existing HoYoPlay install/update/predownload behavior.
* Keep third-party-tool launch fallback behavior intact unless a native installed game executable path is known.
* Add logging and user-visible fallback/error messages for metadata/download failures.

## Acceptance Criteria

* [ ] With no Arknights path configured, Starward can offer install rather than only unsupported-feature messaging.
* [ ] Starting Arknights install creates a task in the existing install task system.
* [ ] Progress updates appear through the existing task progress UI.
* [ ] Pause/resume/stop behavior works for Arknights downloads.
* [ ] Completed installation records an Arknights install path and can transition to launch/start state.
* [ ] Existing miHoYo/HoYoPlay games still install/update/predownload as before.
* [ ] Validation commands pass.

## Definition of Done

* Metadata parsing/package preparation has focused tests where feasible.
* Errors are logged with enough context to diagnose API/package failures.
* Provider-specific logic is isolated enough that HoYoPlay code paths remain easy to reason about.
* Lint/type-check/build validation passes.

## Technical Approach

Introduce the smallest provider boundary necessary for Arknights package discovery and task file preparation. Reuse the current RPC `GameInstallContext` and task state model, adding Arknights-specific preparation logic only where package metadata differs from HoYoPlay. Do not use package URLs observed in local logs as the durable source of truth; those are research evidence only.

## Out of Scope

* Repair support unless Hypergryph package metadata provides enough file verification data for a safe MVP.
* Predownload support unless official metadata exposes a clear predownload channel.
* Hypergryph account login, announcements, or web launcher embedding.
* Non-CN Arknights distribution variants.
* Hard-coding the current `73.0.0` package CDN URLs as a permanent implementation source.

## Resolved Dependency

* `05-07-hypergryph-package-metadata-endpoint` identified and re-verified the official latest-package endpoint on 2026-05-12. Implementation can proceed using the endpoint and schema documented in the research artifacts.

## Technical Notes

* Starward currently gates download capability with `GameLauncherService.IsHoYoPlayGame()`.
* `GameId.FromGameBiz(GameBiz.arknights_cn)` currently returns null, so Arknights cannot enter HoYoPlay install paths.
* Useful existing references:
  * UI state and start button flow: `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs`
  * install service client: `src/Starward/Features/GameInstall/GameInstallService.cs`
  * RPC package preparation: `src/Starward.RPC/GameInstall/GamePackageService.cs`
  * task execution: `src/Starward.RPC/GameInstall/GameInstallService.cs`
* Research artifacts:
  * `../05-07-hypergryph-arknights-download/research/hypergryph-launcher-assets-api.md`
  * `../05-07-hypergryph-arknights-download/research/starward-download-architecture.md`
  * `../05-07-hypergryph-arknights-download/research/hypergryph-package-endpoint-reverification.md`
