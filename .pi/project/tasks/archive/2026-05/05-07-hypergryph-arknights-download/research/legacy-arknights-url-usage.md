# Research: Legacy Arknights download URL usage

- Query: Find where legacy Akamai/`ak-conf` Arknights download URLs are still referenced in this repo/task and what needs changing conceptually.
- Scope: internal
- Date: 2026-05-12

## Findings

### Files found

- `src/Starward.Core/Hypergryph/HypergryphClient.cs` - current Hypergryph latest-package client; uses the official `launcher.hypergryph.com/api/game/get_latest` endpoint, not legacy package URLs.
- `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs` - current package schema and converter; package URLs come from live endpoint response.
- `src/Starward.Core/Hypergryph/HypergryphJsonContext.cs` - JSON source-generation registration for Hypergryph latest package metadata.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs` - Arknights capability and latest-version branches.
- `src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs` - UI-side Arknights latest package fetch before install.
- `src/Starward/Features/GameInstall/GameInstallService.cs` - maps `GameBiz.arknights_cn` to the synthetic Hypergryph install `GameId`.
- `src/Starward.RPC/GameInstall/GamePackageService.cs` - RPC-side Arknights package preparation branch.
- `src/Starward.RPC/GameInstall/GameInstallService.cs` - Arknights channel/sub-channel config write during install finalization.
- `.pi/project/tasks/05-07-hypergryph-arknights-download/research/hypergryph-launcher-assets-api.md` - prior research notes and the 2026-05-12 endpoint re-verification.
- `.pi/project/tasks/05-07-hypergryph-arknights-download/prd.md` - task requirements explicitly reject hard-coding current package CDN URLs.

### Search results

Repository/task searches for these terms found no live source-code references to legacy Akamai or `ak-conf` Arknights download URLs:

- `ak-conf`
- `Akamai`
- `akamai`
- `arknights.client`
- `client.arknights`
- `production_073` in source files

The only package CDN host found in task notes is `ak.hycdn.cn`, recorded as returned by the current official endpoint. The only source-code package metadata endpoint is `launcher.hypergryph.com/api/game/get_latest`.

### Code patterns

- `src/Starward.Core/Hypergryph/HypergryphClient.cs:28` constructs `https://launcher.hypergryph.com/api/game/get_latest?...`; this is the current source of package metadata and should remain the single source of current package URLs.
- `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs:83` maps every response `pkg.packs[]` entry into a `GamePackageFile`, so individual CDN URLs are runtime data rather than checked-in constants.
- `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs:101` preserves `pkg.file_path` as `ResListUrl`, which is also runtime endpoint data.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs:68` permits install package flow for HoYoPlay games and Arknights only.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs:82` leaves predownload HoYoPlay-only; no legacy Arknights predownload URL path exists.
- `src/Starward/Features/GameLauncher/GameLauncherService.cs:280` fetches latest version by `GameBiz`; `src/Starward/Features/GameLauncher/GameLauncherService.cs:284` calls `HypergryphClient.GetLatestArknightsGameAsync()` for Arknights.
- `src/Starward/Features/GameInstall/InstallGameDialog.xaml.cs:137` fetches live Hypergryph latest metadata for Arknights before converting it for package-size UI.
- `src/Starward/Features/GameInstall/GameInstallService.cs:299` routes `GameBiz.arknights_cn` to `HypergryphGamePackageConverter.CreateArknightsGameId()`.
- `src/Starward.RPC/GameInstall/GamePackageService.cs:119` diverts Arknights away from HoYoPlay package preparation.
- `src/Starward.RPC/GameInstall/GamePackageService.cs:207` fetches the same live Hypergryph latest metadata in RPC before preparing task files.
- `src/Starward.RPC/GameInstall/GamePackageService.cs:214` creates a compressed-package task from the converted `GamePackageResource`.
- `src/Starward.RPC/GameInstall/GameInstallService.cs:814` writes Arknights channel metadata into the final config instead of relying on a legacy download URL convention.

### Conceptual changes needed

- Do not add or preserve static Akamai/`ak-conf` package URLs. The repo currently has no such source-code references, and the PRD explicitly says not to hard-code observed package URLs.
- Keep the official latest-package endpoint as the package URL source, because it returns the current CDN URLs, MD5 hashes, sizes, file manifest URL, and manifest MD5 together.
- Treat `ak.hycdn.cn` package and manifest URLs as response data. They can appear in logs/research examples but should not become permanent constants.
- Leave repair, predownload, and patch update behavior gated until official non-null `patch` or repair manifest behavior is observed; inventing old URL formats would bypass the current official schema.

### External references

- `https://launcher.hypergryph.com/api/game/get_latest` - verified official source for current Arknights PC package metadata.
- `https://ak.hycdn.cn/...` - CDN host returned by the official endpoint for split package and manifest URLs.
- No Akamai or `ak-conf` external URL was found in the current repo/task scope.

### Related specs

- `.pi/project/spec/backend/index.md` - keep API access behind C# service/client boundaries.
- `.pi/project/spec/backend/error-handling.md` - package metadata/download failures should be visible and logged.
- `.pi/project/spec/shared/code-quality.md` - follow current local patterns instead of introducing unrelated constants or provider logic.
- `.pi/project/spec/guides/pre-implementation-checklist.md` - verify existing patterns and avoid stale assumptions before implementation.

## Caveats / Not Found

- This pass did not find any legacy Akamai/`ak-conf` URL usage in source code, task JSONL, PRD, or existing research under `.pi/project/tasks/05-07-hypergryph-arknights-download/`.
- Older package URLs may exist in external discussions or stale local logs outside this task/repo, but they are not part of the current Starward implementation surface.
- The current `ak.hycdn.cn` package URLs are not "legacy" in this evidence set; they are live CDN URLs returned by the official `get_latest` endpoint.
- `grill-me` was not needed because this was code archaeology and endpoint verification, not an unresolved design decision interview.
