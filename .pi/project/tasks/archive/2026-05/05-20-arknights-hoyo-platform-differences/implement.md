# Implement Plan: 明日方舟 / Hypergryph 与 HoYoPlay 能力差异矩阵

## Scope

This planning task does not implement product code. It finishes when the capability matrix, follow-up task split, safety boundaries, and user-visible status strategy are reviewed and accepted.

## Current Status Update - 2026-05-20

- Planning/matrix work is complete and the task status is now `completed`.
- P1 follow-up `05-20-arknights-hypergryph-launcher-feed` has been implemented, submitted, pushed, and archived.
- Implementation commit: `60f973d feat: add Hypergryph launcher feed`.
- Build validation after the P1 implementation:
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore` succeeded with 0 warnings / 0 errors.
  - `./build.ps1 -Architecture x64` succeeded and produced `build/Starward/Starward.exe` plus `build/Starward/app-1.0.0/`.
- P1 shipped scope:
  - `arknights_cn` launcher page fetches public Hypergryph `batch_proxy` content.
  - Banner-only feed is supported when announcements are empty.
  - Links open externally and are restricted to public `http/https` URLs.
  - HoYoPlay launcher content, in-game notices, red-dot, and game-record UID paths remain isolated from Arknights.
- Remaining follow-up candidates are P2/P3 only: screenshot management, Arknights settings contract research, Account Center role/UID discovery research, repair/predownload research, and non-CN channel contracts.

## Planning Completion Checklist

- [x] `prd.md` states the task is planning-only and does not implement announcement/feed/red-dot behavior.
- [x] `prd.md` acceptance criteria cover capability matrix completeness, evidence labels, provider boundaries, follow-up MVP, and user-visible status strategy.
- [x] `design.md` covers the required capability domains:
  - [x] launcher banner/news/announcement feed;
  - [x] in-game announcement window and red dot;
  - [x] install/update/package view/repair/predownload;
  - [x] direct launch/custom launch;
  - [x] login/account switcher/auth ticket;
  - [x] gacha/headhunting records;
  - [x] battle record/daily note/SelfQuery;
  - [x] settings/registry/config;
  - [x] screenshots/screenshot management;
  - [x] cloud game/hard link;
  - [x] channels/global/Bilibili/Endfield;
  - [x] local UID/role discovery;
  - [x] visual assets/background/thumbnail;
  - [x] official launcher logs/cache/local files.
- [x] `design.md` explicitly separates `arknights_cn` from future placeholders (`arknights_global`, `arknights_bilibili`, `endfield_*`).
- [x] `design.md` includes user-visible status / copy strategy.
- [x] `design.md` lists follow-up tasks with priority and out-of-scope boundaries.

## Follow-up Task Queue

### P1: Hypergryph launcher feed for Arknights CN - completed

Dedicated implementation task:

- Task: `05-20-arknights-hypergryph-launcher-feed`
- Archived at: `.pi/project/tasks/archive/2026-05/05-20-arknights-hypergryph-launcher-feed`
- Commit: `60f973d feat: add Hypergryph launcher feed`

Completed scope:

- Fetches public launcher content from `launcher.hypergryph.com/api/proxy/web/batch_proxy`.
- Uses `get_banner` and `get_announcement` for `arknights_cn`.
- Shows feed in launcher area and opens links externally.
- Caches briefly like HoYoPlay launcher content.
- Supports banner-only response when announcements are empty.

Still intentionally not included:

- red dot/unread status;
- independent announcement WebView/window;
- WebView JS injection;
- account-bound/personalized content;
- HoYoPlay `GameId` / `LauncherId` reuse.

### P2: Arknights screenshot management basic support

Create a dedicated implementation task before writing code.

Required scope:

- Enable screenshot page for `arknights_cn` only after adapting code paths that currently expect `CurrentGameId` / HoYoPlay config.
- Use Starward screenshot folder named from `Arknights.exe`.
- Support user external folders.

Must not include:

- automatic Arknights in-game screenshot folder detection until real evidence exists.

### P2/P3: Arknights settings contract research

Create a research task before implementation.

Required scope:

- Verify Arknights Windows registry/config location with real sample or official/local evidence.
- Prefer read-only validation first.
- Design backup/rollback before any write.

Must not include:

- guessed registry keys;
- writes through `GameBiz.GetGameRegistryKey()` fallback to `HKEY_CURRENT_USER`;
- enabling HoYo Unity registry writer for Arknights without a dedicated contract.

### Low priority: Hypergryph Account Center role/UID discovery research

Create a research task only after public/local evidence warrants it.

Required scope:

- Investigate whether official Account Center WebView can safely expose UID/nickname/role list.
- Persist only non-sensitive identifiers if allowed.

Must not include:

- game login authorization/auth ticket;
- automatic account switching;
- token/Cookie/device-secret/private-signature persistence.

### Low priority candidates only

Do not create standalone implementation tasks yet:

- battle record / daily note / SelfQuery;
- Hypergryph repair / predownload;
- global/Bilibili/Endfield package management.

These depend on independent official contracts.

## Must-read Evidence Before Follow-up Implementation

- `.pi/project/tasks/05-20-arknights-hoyo-platform-differences/prd.md`
- `.pi/project/tasks/05-20-arknights-hoyo-platform-differences/design.md`
- `.pi/project/tasks/archive/2026-05/05-07-hypergryph-arknights-download/research/hypergryph-launcher-assets-api.md`
- `.pi/project/tasks/archive/2026-05/05-13-hypergryph-platformization-prd/prd.md`
- `.pi/project/tasks/archive/2026-05/05-03-adapt-arknights-game-frameworks/research/arknights-gacha-settings.md`
- `.pi/project/spec/guides/external-provider-research-guide.md`
- `.pi/project/spec/guides/cross-layer-thinking-guide.md`
- `.pi/project/spec/guides/pre-implementation-checklist.md`
- `.pi/project/spec/backend/type-safety.md`
- `.pi/project/spec/frontend/type-safety.md`

## Code Paths to Re-check Before Any Follow-up Code

- `src/Starward/Features/GameFeatureConfig.cs`
- `src/Starward/Features/GameLauncher/GameBannerAndPost.xaml(.cs)`
- `src/Starward/Features/GameLauncher/GameNoticeWindow.xaml(.cs)`
- `src/Starward/Features/GameLauncher/GameNoticeService.cs`
- `src/Starward.Core/GameNotice/GameNoticeClient.cs`
- `src/Starward.Core/Hypergryph/HypergryphClient.cs`
- `src/Starward.Core/Hypergryph/HypergryphGameId.cs`
- `src/Starward/Features/GameLauncher/GameLauncherService.cs`
- `src/Starward/Features/Screenshot/ScreenshotPage.xaml(.cs)`
- `src/Starward/Features/GameSetting/GameSettingPage.xaml(.cs)`
- `src/Starward/Features/GameSetting/GameSettingService.cs`
- `src/Starward.Core/GameBiz.cs`
- `src/Starward.Core/GameRegistry.cs`

## Explicit No-go Paths

- Do not route Hypergryph games through HoYoPlay `GameId.FromGameBiz` / `LauncherId.FromGameBiz` fallbacks.
- Do not call `HoYoPlayService.GetGameContentAsync` for Arknights launcher content.
- Do not call `GameNoticeClient.GetGameNoticeUrl` or `IsNoticeAlertAsync` for Hypergryph games.
- Do not reuse `GameNoticeWindow` for Hypergryph until a provider-neutral or Hypergryph-specific window exists.
- Do not reuse `GameRecordService` / `HyperionClient` / `HoyolabClient` for Hypergryph account-bound features.
- Do not enable Arknights game setting writes through existing HoYo registry methods.
- Do not persist or log Hypergryph account token, role token, Cookie, device secret, or private signature material.
- Do not copy `arknights_cn` package/content endpoints to global/Bilibili/Endfield channels.

## Validation for This Planning Task

Because this task is documentation/planning-only, validation is document review rather than build/test execution:

- [x] Review `prd.md` and `design.md` for contradictions.
- [x] Confirm all user decisions are reflected in `prd.md` Decisions.
- [x] Confirm `design.md` matrix has no “reuse HoYo path for Hypergryph” recommendation.
- [x] Confirm follow-up tasks have explicit out-of-scope sections.
- [x] Ask for user review before marking planning complete.

## Child Task Breakdown - 2026-05-21

The remaining unresolved platform differences have been split into child tasks under this parent epic:

| Priority | Child task | Difference tracked |
| --- | --- | --- |
| P1 done | `05-20-arknights-hypergryph-launcher-feed` | Launcher banner/news/feed; completed and archived. |
| P2 | `05-21-arknights-in-game-announcement-window` | Independent Hypergryph announcement window. |
| P3 | `05-21-arknights-announcement-red-dot-contract` | Announcement red dot / unread contract. |
| P3 | `05-21-arknights-repair-contract` | Repair/file verification contract. |
| P3 | `05-21-arknights-predownload-contract` | Predownload/staged package contract. |
| P3 | `05-21-arknights-account-login-boundaries` | Login/account switch/auth ticket boundaries. |
| P3 | `05-21-arknights-account-center-role-uid-research` | Account Center UID/role discovery. |
| P3 | `05-21-arknights-battle-record-contract` | Battle record contract. |
| P3 | `05-21-arknights-daily-note-contract` | Daily note/realtime status contract. |
| P3 | `05-21-arknights-self-query-contract` | SelfQuery contract. |
| P2 | `05-21-arknights-screenshot-management-basic` | Basic screenshot management. |
| P2 | `05-21-arknights-settings-registry-contract` | Windows settings/registry contract. |
| P3 | `05-21-arknights-cloud-game-contract` | Cloud game contract. |
| P3 | `05-21-arknights-hardlink-support-research` | Hardlink support risk research. |
| P3 | `05-21-hypergryph-non-cn-channel-contracts` | Global/Bilibili/Endfield provider contracts. |
| P2 | `05-21-arknights-visual-assets-provider` | Public visual assets/background provider alignment. |

Parent task status is kept as `planning` because it now acts as the tracking epic for these child tasks.
