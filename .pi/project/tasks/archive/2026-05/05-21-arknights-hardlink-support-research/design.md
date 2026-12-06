# Design: 明日方舟硬链接安装支持风险研究

## Scope

This task records whether `arknights_cn` can safely use Starward's existing hardlink install optimization.

Supported for this task:

- Review existing Starward hardlink gates and RPC hardlink behavior.
- Review Hypergryph package conversion shape.
- Record a No-Go decision and future proof requirements.

Not supported for this task:

- Enabling `SupportHardLink` for Arknights.
- Reusing HoYo hardlink path mapping for Hypergryph games.
- Hardlinking installed Arknights files without a verified file-level manifest.

## Evidence

Current Starward hardlink flow:

- `InstallGameDialog` exposes hardlink UI only through `GameFeatureConfig.FromGameId(gameId).SupportHardLink`.
- `GameInstallService.GetHardLinkPathAsync(GameId, installPath)` only operates on `GameId` and looks for other same-game server install paths.
- `GamePackageService` assigns `GameInstallFile.HardLinkTarget` after task files are built.
- `GameInstallHelper.HardLinkAsync(...)` validates the source file MD5 and size before creating a temp hardlink and replacing destination.

This is safe only when task files represent the final file paths and MD5 values expected by the installer.

Hypergryph package evidence:

- `HypergryphGamePackageConverter.ToGamePackage(...)` maps `pkg.packs[]` into `GamePackageFile` compressed package entries.
- `HypergryphGamePackagePack` exposes URL, MD5, and package size for split packages.
- `pkg.file_path` and `game_files_md5` are recorded as metadata evidence, but the existing spec keeps repair disabled until file-level manifest semantics are proven.
- Current verified Hypergryph package support proves package download/install, not same-version installed-tree file reuse.

Current capability state:

- `GameFeatureConfig.arknights_cn` does not set `SupportHardLink`.
- Hypergryph repair and predownload capabilities remain disabled.

## Decision

Status for Arknights hardlink support is No-Go.

Reasoning:

- Existing hardlink behavior is tied to HoYo `GameId` and HoYo package/file-manifest planning.
- Current Hypergryph package conversion gives Starward compressed package archives, not a verified list of final installed files with per-file MD5 and stable relative paths.
- Hardlinking installed Arknights files without a file-level manifest risks linking stale, mutable, deleted, or launcher-managed files into a new install/update task.
- Hardlinking package archives is not enough to justify `SupportHardLink`; archive reuse would need a separate cache/package-store design and cleanup policy.

Future support requires:

- official or launcher-derived file manifest with final installed relative paths, sizes, and hashes;
- proof of update/repair behavior for same-version and cross-version installs;
- explicit exclusion rules for mutable local state, logs, screenshots, cache, SDK/account files, and launcher-managed metadata;
- rollback strategy for failed link/verify/extract/update operations;
- tests proving unsupported Hypergryph channels and unverified versions do not enter hardlink paths.

## Validation

- Confirm `arknights_cn` does not set `SupportHardLink`.
- Confirm current hardlink UI path depends on `GameId` and feature config.
- Confirm Hypergryph package conversion remains compressed-package based.
- Record tracked backend spec No-Go contract.
