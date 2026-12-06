# 2026-06-04 Starward Hypergryph Long-term Memory

## Context

- This note was created because no existing Obsidian vault was found in the repo or user profile search. New vault: `docs/knowledge/`.
- Existing Trellis study/journal style: `.pi/project/workspace/Muelsyse/journal-1.md` uses dated sessions with Summary / Main Changes / Testing / Next Steps. This vault keeps that Obsidian-compatible Markdown style while separating durable memory from session logs.
- Scope includes archived Trellis tasks, not only current diff:
  - `.pi/project/tasks/archive/2026-06/05-31-google-play-games-multiserver/`
  - `.pi/project/tasks/archive/2026-06/06-01-hypergryph-incremental-updates/`
  - `.pi/project/tasks/archive/2026-06/06-02-endfield-background-auto-update/`
  - `.pi/project/tasks/archive/2026-06/06-02-endfield-gacha-api-design/`
  - `.pi/project/tasks/archive/2026-06/06-03-endfield-announcement-not-showing/`
  - `.pi/project/tasks/archive/2026-06/06-03-hypergryph-official-game-settings/`
  - `.pi/project/tasks/archive/2026-06/06-03-skland-arknights-profile/`
  - Active on 2026-06-04, archived on 2026-07-16: `.pi/project/tasks/archive/2026-07/06-04-hide-ak-global-enable-skland-bilibili/`
  - Documentation task archived on 2026-07-16: `.pi/project/tasks/archive/2026-07/06-04-summarize-today-memory-notes/`

## Durable Invariants

### Game identity and capability boundaries

- `GameBiz` is Starward's persisted cross-feature identity. Non-HoYoPlay games must remain separate from HoYoPlay `GameId` / `LauncherId`.
- Hypergryph capabilities are not implied by game existence. Keep package/feed/repair/predownload/announcement/background/Skland gates explicit and testable.
- Compatibility constants can remain known while the selector hides entries. Example after today's work:
  - `GameBiz.arknights_global` remains known/compatible but is hidden from built-in selectable list and Hypergryph auto-search.
  - `GameBiz.endfield_global` similarly remains compatibility-only for several paths.
- User-facing selector visibility is controlled in several places; future edits must check all of them:
  - `src/Starward.Core/GameBiz.cs` (`AllGameBizs`, `IsKnown`)
  - `src/Starward/Features/GameSelector/GameSelector.xaml.cs` (`IsSelectableGameBiz`, default family entries, `HypergryphAutoSearchCandidates`)
  - `src/Starward/Features/GameFeatureConfig.cs` (`SupportedPages`)
  - `src/Starward.ContractTests/Program.cs` (capability and selector contracts)

### Skland / 森空岛 contracts

- Skland profile support is scoped to Arknights official + Bilibili role-training/profile data. It does **not** prove sign-in, forum, cultivate planning, international server, or persistent login.
- Verified Skland flow uses:
  - `gen_scan/login`
  - `scan_status`
  - `token_by_scan_code`
  - `oauth2/v2/grant`
  - `api/v1/user/auth/generate_cred_by_code`
  - `api/v1/game/player/binding`
  - `api/v1/game/player/info?uid={uid}`
- `api/v1` and `web/v1` `generate_cred_by_code` were both probed as usable, but Starward intentionally implements only the single `api/v1` endpoint. Do not add silent `web/v1` fallback without a new documented task.
- Signed Skland requests use the Android empty-field profile:
  - `platform=""`, `dId=""`, `vName=""`
  - Android Skland UA
  - HMAC-SHA256 over `path + queryOrBody + timestamp + headerJson`, then MD5 hex.
- Skland credentials are transient only: never persist/log/export `cred`, credential `token`, OAuth token, `sign`, scan URL, Cookie, real device ID, or device secret.
- As of 2026-06-04, Bilibili Skland is enabled by active channel binding:
  - `arknights_cn` -> `channelMasterId == "1"`
  - `arknights_bilibili` -> `channelMasterId == "2"`
  - default UID can be preferred only within the selected channel.
  - no cross-channel fallback.
- Source files:
  - `src/Starward.Core/Skland/SklandClient.cs`
  - `src/Starward.Core/Skland/SklandAuthModels.cs`
  - `src/Starward.Core/Skland/SklandProfileModels.cs`
  - `src/Starward/Features/Skland/SklandService.cs`
  - `src/Starward/Features/Skland/SklandPage.xaml(.cs)`
  - `.pi/project/spec/backend/skland-arknights-profile.md`

### Endfield / Hypergryph lessons from archived tasks

- Endfield CN/Bilibili gacha and announcement support landed in commit `c85f2cd`.
  - Endfield gacha lives under existing Arknights gacha service/model area rather than a fully separate feature silo.
  - Credential capture and export/import records must preserve active `GameBiz`; never collapse Endfield/Arknights or official/Bilibili into one implicit source.
- Endfield announcement WebView issue was not an announcement URL problem. Root cause: WebView2 environment conflict.
  - Starward sets process-level `WEBVIEW2_USER_DATA_FOLDER`.
  - Creating a second custom `CoreWebView2Environment` with different options/user-data folder in the announcement window caused `COMException 0x8007139F`.
  - Fix:正文公告 WebView uses parameterless `EnsureCoreWebView2Async()` and reuses the process/default environment; no fallback URL or retry loop.
- Hypergryph official game settings landed in commit `ac8ddf0`.
  - Official-only scope: `arknights_cn`, `endfield_cn`.
  - Unity PlayerPrefs registry keys are edited, but unknown JSON fields in Hypergryph settings blobs must be preserved.
  - Bilibili/global settings remain out of scope until independently verified.
- Endfield launcher background auto-update archived task established:
  - `endfield_cn` and `endfield_bilibili` can use verified launcher `get_main_bg_image` public endpoint.
  - Reuse existing `LauncherVisualAssets`, URL validation, MD5 cache path; do not create a second background pipeline.
  - Global remains hidden/compatibility until separately scoped.
- Hypergryph incremental updates archived task established:
  - update planning should pass local `config.ini` game version into official `get_latest`.
  - prefer valid `patch.patches[]` for update; install/no-version still uses full `pkg.packs[]`.
  - malformed patch URL/size/MD5 must fail before download planning.
- Google Play Games / multi-server archived task established:
  - Google Play Games branded installer is not an executable Starward package source.
  - Server switching is a local overlay capability, separate from package install/update/repair/predownload.

## Today's Concrete Changes

### Committed today

- `fbe348c feat: add Skland Arknights profile page`
  - Added `src/Starward.Core/Skland/*` client/models/json context.
  - Added `src/Starward/Features/Skland/*` page/service/QR code.
  - Registered Skland services in `src/Starward/AppConfig.ServiceProvider.cs`.
  - Added `NavigationViewItem_Skland` via `MainView.xaml(.cs)` and `GameFeatureConfig` gate.
  - Added contract checks in `src/Starward.ContractTests/Program.cs`.

### Selector task resolved on 2026-07-16

- `ef3020f fix: hide Arknights Global from selector` completed the remaining visibility boundary:
  - `src/Starward.Core/GameBiz.cs`: removed `arknights_global` from `AllGameBizs`; kept `IsKnown` compatibility.
  - `src/Starward/Features/GameSelector/GameSelector.xaml.cs`: `IsSelectableGameBiz` hides `arknights_global`; non-zh UI no longer uses global as Arknights family entry; auto-search excludes global.
  - `src/Starward/Features/GameFeatureConfig.cs`: `arknights_bilibili` includes `SklandPage`.
  - `src/Starward/Features/Skland/SklandPage.xaml.cs`: local support guard allows `arknights_cn` or `arknights_bilibili`; login passes `CurrentGameBiz` to service.
  - `src/Starward/Features/Skland/SklandService.cs`: `CompleteLoginAsync(GameBiz gameBiz, ...)`; binding selection filters by `channelMasterId`.
  - `src/Starward.ContractTests/Program.cs`: contracts for hidden global, Bilibili Skland page, channel binding, selector default entry.
  - `.pi/project/spec/backend/skland-arknights-profile.md`: updated from CN-only to CN+Bilibili contract.

## Validation Commands to Reuse

```powershell
dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore
```

```powershell
dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore
```

```powershell
git diff --check -- "src/Starward.Core/GameBiz.cs" "src/Starward/Features/GameSelector/GameSelector.xaml.cs" "src/Starward/Features/GameFeatureConfig.cs" "src/Starward/Features/Skland/SklandPage.xaml.cs" "src/Starward/Features/Skland/SklandService.cs" "src/Starward.ContractTests/Program.cs"
```

Skland sensitive-data review:

```powershell
rg "cred|token_by_scan_code|generate_cred|scanCode|sign|dId" "src/Starward" "src/Starward.Core"
rg "Log.*cred|Log.*token|Log.*sign|logger.*cred|logger.*token|logger.*sign" "src/Starward" "src/Starward.Core"
rg "Clipboard|SetContent|auth/refresh|web/v1|deviceprofile|portal101|fp-it" "src/Starward/Features/Skland" "src/Starward.Core/Skland"
```

## Future Session Checklist

- Before changing Hypergryph visibility, search `AllGameBizs`, `IsSelectableGameBiz`, `HypergryphAutoSearchCandidates`, `GameFeatureConfig`, and contract tests together.
- Before enabling a capability for Bilibili/global, ask: is this package management, presentation, launcher visual asset, settings, gacha, announcement, Skland, or direct launch? Each has separate proof.
- Do not make hidden games unknown unless persisted compatibility should intentionally break.
- Do not add fallback endpoints for Skland or Hypergryph package operations without explicit documented evidence and tests.
- If WebView2 fails, check process-level environment/user-data-folder conflicts before changing URLs or auth flow.
