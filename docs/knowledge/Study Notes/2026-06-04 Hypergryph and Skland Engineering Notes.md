# 2026-06-04 Hypergryph and Skland Engineering Notes

## Why this note exists

Previous durable notes in this repo were mostly Trellis journal/spec artifacts, not a user-openable Obsidian vault. This note creates an Obsidian-compatible study format under `docs/knowledge/`, while preserving the earlier journal habit:

- start with summary;
- list main changes;
- record tests/commands;
- end with reusable next-step heuristics.

Unlike a pure changelog, this note includes archived Trellis tasks and work that was pending on 2026-06-04 so future implementation sessions can recover the reasoning.

## Session Summary

Today's Starward work expanded Hypergryph/Arknights/Endfield support in three layers:

1. **Skland Arknights profile page** was committed as `fbe348c`.
2. **Arknights Global hidden + Skland opened for Bilibili** was implemented in the worktree; the remaining selector boundary was committed as `ef3020f` on 2026-07-16.
3. **Archived June tasks** provide background contracts for Endfield gacha/announcements, Hypergryph settings, background assets, incremental updates, and Google Play/multi-server boundaries.

## Change Map

### 1. Skland profile page (`fbe348c`)

Main files:

- `src/Starward.Core/Skland/SklandClient.cs`
- `src/Starward.Core/Skland/SklandApiRequests.cs`
- `src/Starward.Core/Skland/SklandApiResponse.cs`
- `src/Starward.Core/Skland/SklandAuthModels.cs`
- `src/Starward.Core/Skland/SklandProfileModels.cs`
- `src/Starward.Core/Skland/SklandJsonContext.cs`
- `src/Starward/Features/Skland/SklandPage.xaml`
- `src/Starward/Features/Skland/SklandPage.xaml.cs`
- `src/Starward/Features/Skland/SklandService.cs`
- `src/Starward/Features/Skland/SklandQrCode.cs`
- `src/Starward/AppConfig.ServiceProvider.cs`
- `src/Starward/Features/GameFeatureConfig.cs`
- `src/Starward/Features/ViewHost/MainView.xaml(.cs)`
- `src/Starward.ContractTests/Program.cs`

What changed:

- Added a dedicated `SklandClient` for scan/OAuth/credential/binding/player-info calls.
- Added signed request support using verified Android empty-field headers.
- Added WinUI `SklandPage` with QR login, session-only credentials, overview stats, filters, character cards, and refresh.
- Added navigation item `NavigationViewItem_Skland`, gated through `GameFeatureConfig.SupportedPages`.
- Added contract tests to keep navigation/capability gates explicit.

Learning:

- Skland data is cross-layer by nature: UI page -> feature service -> core HTTP client -> official API -> transient memory -> UI. Treat it as a contract, not page-local glue.
- Signed API support should be implemented as one verified path. Multiple possible endpoints (`api/v1`, `web/v1`) are evidence for future work, not permission for silent fallback.
- QR/scan URLs and credentials are sensitive even when short-lived; avoid logging raw progress payloads.

### 2. Hide Arknights Global + enable Skland for Bilibili (`ef3020f` closure)

Main files:

- `src/Starward.Core/GameBiz.cs`
- `src/Starward/Features/GameSelector/GameSelector.xaml.cs`
- `src/Starward/Features/GameFeatureConfig.cs`
- `src/Starward/Features/Skland/SklandPage.xaml.cs`
- `src/Starward/Features/Skland/SklandService.cs`
- `src/Starward.ContractTests/Program.cs`
- `.pi/project/spec/backend/skland-arknights-profile.md`
- `.pi/project/tasks/archive/2026-07/06-04-hide-ak-global-enable-skland-bilibili/prd.md`

What changed:

- `GameBiz.arknights_global` was removed from `AllGameBizs`, but kept as a known compatibility value.
- `GameSelector.IsSelectableGameBiz` now hides both `arknights_global` and `endfield_global`.
- The Arknights selector family entry is always `arknights_cn`; non-zh UI no longer resurrects global by default.
- `HypergryphAutoSearchCandidates` no longer contains `arknights_global`.
- `arknights_bilibili` now includes `SklandPage` in `GameFeatureConfig.SupportedPages`.
- `SklandPage` local guard now allows `arknights_cn` and `arknights_bilibili`.
- `SklandService.CompleteLoginAsync` now takes active `GameBiz`; binding selection maps channels explicitly:
  - official: `channelMasterId == "1"`;
  - Bilibili: `channelMasterId == "2"`.
- Contract tests assert selector hiding, page support, and binding-channel mapping.

Learning:

- Hiding a game is not the same as deleting its identity. Preserve `IsKnown()` for compatibility unless the task explicitly breaks old config.
- Selector visibility had three resurrection paths: built-in list, language-dependent family entry, and auto-search candidates. All must be checked together.
- Bilibili Skland support should not mean “pick any non-official binding.” The durable contract is `channelMasterId`, not `isOfficial` alone.

### 3. Endfield gacha and announcements (`c85f2cd`, archived)

Relevant archived tasks:

- `.pi/project/tasks/archive/2026-06/06-02-endfield-gacha-api-design/`
- `.pi/project/tasks/archive/2026-06/06-03-endfield-announcement-not-showing/`

Main files from commit:

- `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs`
- `src/Starward.Core/Gacha/Arknights/EndfieldApiRequests.cs`
- `src/Starward.Core/Gacha/Arknights/EndfieldAuthModels.cs`
- `src/Starward.Core/Gacha/Arknights/EndfieldGachaModels.cs`
- `src/Starward.Core/Gacha/Arknights/EndfieldGachaType.cs`
- `src/Starward/Features/Gacha/ArknightsGachaCredentialWindow.xaml.cs`
- `src/Starward/Features/Gacha/ArknightsGachaService.cs`
- `src/Starward/Features/Gacha/GachaLogPage.xaml.cs`
- `src/Starward/Features/GameLauncher/ArknightsAnnouncementWindow.xaml(.cs)`
- `.pi/project/spec/backend/arknights-gacha-account-center.md`
- `.pi/project/spec/backend/hypergryph-launcher-content.md`

Important learning:

- Endfield gacha reuse under the Arknights gacha area is acceptable when models/service boundaries preserve `GameBiz` and channel identity.
- Announcement WebView failure root cause was WebView2 environment conflict, not URL/auth failure.
- If a window already uses a process-level `WEBVIEW2_USER_DATA_FOLDER`, avoid creating a second `CoreWebView2Environment` with incompatible options for another WebView in the same flow.
- Fix was structural and minimal: reuse default environment via `EnsureCoreWebView2Async()`; do not add fallback URLs, retries, or alternate announcement feeds.
- Right-top close handling was implemented by mapping page top-right click area to host `close`, without adding a second window button.

### 4. Hypergryph official game settings (`ac8ddf0`, archived)

Relevant archived task:

- `.pi/project/tasks/archive/2026-06/06-03-hypergryph-official-game-settings/`

Main files:

- `src/Starward/Features/GameSetting/GameSettingService.cs`
- `src/Starward/Features/GameSetting/GameSettingPage.xaml(.cs)`
- `src/Starward.ContractTests/Program.cs`

Important learning:

- Official scope only: `arknights_cn` and `endfield_cn`.
- Hypergryph PC settings use Unity PlayerPrefs-style registry keys.
- When editing JSON-like setting blobs such as `common_setting_h2012961537`, preserve unknown fields; do not rewrite the whole blob from only known UI controls.
- Bilibili/global should not be enabled by similarity; verify registry/app behavior first.

### 5. Endfield background auto-update (archived)

Relevant archived task:

- `.pi/project/tasks/archive/2026-06/06-02-endfield-background-auto-update/`

Important learning:

- `endfield_cn` and `endfield_bilibili` have verified public launcher `get_main_bg_image` responses.
- Use existing background pipeline: `LauncherVisualAssets` capability -> launcher visual assets API -> URL validation -> MD5 cache.
- `endfield_global` remains hidden/compatibility for this path; official-site assets are presentation-only, not launcher-main-background proof.

### 6. Hypergryph incremental updates (archived)

Relevant archived task:

- `.pi/project/tasks/archive/2026-06/06-01-hypergryph-incremental-updates/`

Important learning:

- For update operations, pass local `config.ini` `game_version` to official `get_latest`.
- Prefer valid `patch.patches[]` over full `pkg.packs[]` for update planning.
- Install or missing local version must still use full package metadata.
- Patch URL/size/MD5 validation must fail before planning downloads if malformed.

### 7. Google Play Games and multi-server (archived)

Relevant archived task:

- `.pi/project/tasks/archive/2026-06/05-31-google-play-games-multiserver/`

Important learning:

- Google Play Games installer/bootstrapper evidence is not enough to enable Starward install/update/repair/predownload.
- Google Play Games local layout is emulator/container-like, not a standard Windows game root with `Arknights.exe`.
- Server switching is a local overlay operation over an already-installed root. It is not package management.

## Gotchas to remember

- `GameFeatureConfig.FromGameId(...)` only supports normalized HoYoPlay `GameId`. Hypergryph feature gates should use `FromGameBiz(...)`.
- `CurrentGameId` can be null for Hypergryph games; do not force Hypergryph into HoYoPlay paths.
- If a feature page is visible in navigation, it still needs a local guard for direct navigation or messenger-driven navigation.
- Contract tests often assert string patterns in source. When changing method signatures or gates, update the tests to assert the new invariant, not just compile.
- `NUL` exists as an untracked Windows reserved-name file in repo root during this session; avoid whole-repo grep paths that trip over it. Prefer scoped searches under `src/` / `.pi/project/spec/`.

## Validation history from today's active task

Executed after hiding Arknights Global / enabling Bilibili Skland:

```powershell
dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore
```

Result: passed, `0 errors, 0 warnings` on rerun.

```powershell
dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore
```

Result: `Hypergryph capability contracts passed.`

```powershell
git diff --check -- "src/Starward.Core/GameBiz.cs" "src/Starward/Features/GameSelector/GameSelector.xaml.cs" "src/Starward/Features/GameFeatureConfig.cs" "src/Starward/Features/Skland/SklandPage.xaml.cs" "src/Starward/Features/Skland/SklandService.cs" "src/Starward.ContractTests/Program.cs"
```

Result: passed.

## What to do next time

- When asked to “open a feature for B服,” first find the channel identifier field. For Skland binding, it is `channelMasterId`, not localized `channelName` and not only `isOfficial`.
- When asked to “hide a server,” check selector sources and auto-search, but leave compatibility constants unless explicitly told to migrate/delete old configs.
- When adding a Hypergryph capability, update the executable spec under `.pi/project/spec/backend/` if the capability changes API/security/channel contracts.
- When summarizing work, include archived Trellis tasks because many key decisions were made before the latest code diff.
