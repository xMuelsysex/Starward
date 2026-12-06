# 鹰角游戏与 HoYo 功能对齐审计

## Goal

对比 HoYoPlay 游戏与鹰角游戏当前功能矩阵，识别可以安全向 HoYoPlay 体验对齐的鹰角能力、必须先研究的能力、以及仍应 No-Go 的边界，并沉淀为可独立推进的 Trellis 子任务。

## Confirmed Facts

### HoYoPlay 当前能力基线

- HoYoPlay 游戏通过 `GameId.FromGameBiz(...)` 获得 HoYoPlay `GameId`；鹰角 `arknights_*` / `endfield_*` 均明确返回 `null`，不能复用 HoYoPlay identity。
- HoYoPlay 游戏在 `GameFeatureConfig` 中按游戏/服务器启用：启动器、设置、截图、抽卡记录、游戏战绩、SelfQuery、公告窗口、硬链接、云游戏、游戏账号切换、实时便笺等能力。
- HoYoPlay 启动器路径支持包体检查、安装/更新、修复、预下载、动态背景、公告窗口/红点、每日便笺、通行证授权登录等 provider/account 能力。
- HoYoPlay 硬链接、修复、预下载、云游戏、账号切换、每日便笺、战绩、SelfQuery 均依赖 HoYo 特定 API、GameId、manifest/account/cookie/UID contract，不能按名称迁移到鹰角。

### 鹰角当前能力与边界

- `HypergryphGameRegistry` 是鹰角 provider 能力真相源；`GameFeatureConfig` 是页面/本地 UI 能力入口。
- `arknights_cn`：已验证 package metadata/install、launcher feed、announcement window；repair/predownload/red-dot 仍 false。
- `arknights_bilibili`：已验证 package metadata/install 与 public announcement window；launcher feed/repair/predownload/red-dot 仍 false。
- `arknights_global`：已知 GameBiz，但无 Starward 可执行 Windows package metadata；当前仅本地/网页导航能力。
- `endfield_cn` / `endfield_global`：有本地 `Endfield.exe` 与公开官网/启动器下载导航证据，但无 Starward 可执行 Windows package metadata；当前仅本地/网页导航能力。
- `endfield_bilibili`：已知 GameBiz，但无独立 Bilibili 终末地 PC 本地/provider contract；能力应保持最小。
- 鹰角已存在或近期工作树中已出现：官方网页入口、官方下载入口、森空岛社区入口、明日方舟公告 WebView、静态 Arknights/Endfield 视觉 fallback、本地启动/定位/设置/截图、Arknights Account Center 抽卡同步（仅 CN）以及非 CN/Endfield 本地导入导出统计。
- `.pi/project/spec/backend/hypergryph-launcher-content.md` 已记录：Arknights 公告红点/未读 No-Go、Arknights cloud game No-Go、Hypergryph visual assets Deferred/Limited-Go、Skland public community Limited-Go、Skland signed/account APIs No-Go without separate design。
- `.pi/project/spec/backend/external-package-providers.md` 已记录：Hypergryph repair/predownload/hardlink 均 No-Go until official manifest/future-package/file-level contract is proven。
- `.pi/project/spec/backend/arknights-gacha-account-center.md` 已记录：Account Center gacha sync 仅 `arknights_cn` Go；其他鹰角 GameBiz 仅本地 import/export/statistics。

## HoYo vs Hypergryph Gap Matrix

| Capability | HoYoPlay baseline | Hypergryph current status | Decision |
| --- | --- | --- | --- |
| Game selector identities | All supported HoYo GameBiz via HoYoPlay GameId | Arknights/Endfield GameBiz known, GameId null, static icons/thumbnails | Mostly aligned; keep GameBiz-only path |
| Launcher local start / locate / settings | Supported | Supported for known Hypergryph local paths/custom launch where verified | Track polish task |
| Package metadata / install / update | Supported through HoYoPlay/Sophon | `arknights_cn` and `arknights_bilibili` verified; others disabled | Create implementation/polish task for verified channels |
| Repair | Supported for HoYo paths | No verified Hypergryph file manifest | Create research gate task, no implementation yet |
| Predownload | Supported for HoYo paths | No verified future/staged package signal | Create research gate task, no implementation yet |
| Hardlink | Supported for selected HoYo games | Hypergryph file-level reuse contract absent | No-Go; include in repair/predownload research only if manifest emerges |
| Launcher feed/banner/news | Supported through HoYoPlay content | `arknights_cn` verified; Bilibili returns empty; others unverified | Already covered by existing specs/tasks; no new broad task |
| Announcement window | Supported through HoYo `GameNoticeWindow` | Arknights CN/Bilibili public WebView supported; red-dot No-Go | Existing active task covers entry; no duplicate task |
| Announcement red-dot/unread | Supported for HoYo notice API | No Hypergryph unread contract | No-Go, no task except future research if official contract appears |
| Dynamic background / launcher visual assets | HoYo background service and switcher | `get_main_bg_image` verified for Arknights CN but runtime provider deferred | Create implementation task |
| Cloud game | Genshin/ZZZ HoYo cloud paths | No official Hypergryph cloud contract | No-Go, no task now |
| Daily note / game record / account pages | HoYo Hyperion/HoYoLAB account APIs | Skland account APIs require signed/account flow, no approved design | Create security/research task |
| SelfQuery | HoYo-specific | No Hypergryph equivalent contract | No-Go unless Skland/account research proves equivalent |
| Gacha records | HoYo game-local authkey/WebCache; ZZZ account fallback | Arknights Account Center sync for CN; local import/export/stats for other Hypergryph | Already implemented/specified; no new task |
| Official website / download / community public links | HoYo-side launcher/sidebar entries | Hypergryph public website/download/Skland links verified where applicable | Track polish in local launcher UX task |

## Created Child Tasks

1. `05-28-hypergryph-dynamic-launcher-visual-assets` — implement GameBiz-based public visual-assets provider for verified Hypergryph visual assets and fallback behavior.
2. `05-28-hypergryph-verified-channel-install-parity` — ensure verified Hypergryph package channels, especially `arknights_bilibili`, match HoYo install/update/package-page UX while preserving capability gates.
3. `05-28-hypergryph-repair-predownload-research` — research official Hypergryph manifest/patch/preload contracts before any repair/predownload/hardlink enablement.
4. `05-28-skland-account-feature-research` — research Skland account/security boundary for possible game-record/daily-note/account-feature parity.
5. `05-28-hypergryph-local-launcher-ux-parity` — polish GameBiz-only launcher/sidebar/local UX parity and regression-check existing public navigation entries.

## Requirements

- Preserve provider boundaries: do not map Hypergryph games to HoYoPlay `GameId` or HoYo launcher/notice/account APIs.
- Create Trellis child tasks only for actionable feature gaps or necessary research gates.
- Do not create implementation tasks for No-Go capabilities unless a research gate must first prove the official contract.
- Each child task must state HoYo baseline, Hypergryph current status, scope, No-Go boundaries, and acceptance criteria.
- The parent task must record the comparison matrix and task map so future sessions can choose the right child task without repeating the audit.

## Acceptance Criteria

- [x] HoYoPlay baseline features were inspected from repository code/specs.
- [x] Hypergryph current capabilities and No-Go boundaries were inspected from repository code/specs.
- [x] A parent Trellis task exists for the parity audit.
- [x] Child Trellis tasks exist for all actionable implementation/research gaps identified in this audit.
- [x] No child task asks to reuse HoYoPlay GameId, HoYo notice, HoYo account, or HoYo package APIs for Hypergryph games.
- [x] No task enables Hypergryph red-dot, cloud game, hardlink, repair, predownload, Skland account, or SelfQuery without a separate official-contract/security research gate.
- [x] Existing active Arknights announcement-entry task is not duplicated; it is recognized as already covering announcement-window parity.

## Out of Scope

- Implementing any feature in this audit turn.
- Committing changes.
- Enabling Hypergryph red-dot/unread, cloud game, hardlink, repair, predownload, or Skland account APIs without future verified contracts.
- Treating public website/download/community navigation as provider/package/account proof.

## Notes

- This parent task is an audit/planning container. Implementation should happen in child tasks after their planning artifacts are reviewed and started.

## Final Completion Summary

All five child tasks from the audit were completed and archived in order:

1. `05-28-hypergryph-dynamic-launcher-visual-assets`
   - Implemented GameBiz-based `arknights_cn` dynamic main background support through the public `get_main_bg_image` endpoint.
   - Added capability gating, MD5 validation, cache/fallback behavior, and launcher/background switcher integration.
   - Kept Bilibili/global/Endfield visual-assets runtime No-Go until independently verified.

2. `05-28-hypergryph-repair-predownload-research`
   - Researched `get_latest` version matrix, `file_path`, `game_files_md5`, `patch`, `pre_patch`, and hardlink evidence for CN/Bilibili.
   - Concluded repair, predownload, and hardlink remain No-Go because no readable file manifest, staged/future package signal, or installed-tree file-level contract is proven.
   - Updated provider specs with 2026-05-28 research results.

3. `05-28-skland-account-feature-research`
   - Mapped HoYo account-state features to Skland candidates and probed public/config/signed/account endpoints without persisting sensitive credentials.
   - Concluded public Skland navigation/config remain Limited-Go; Skland feed/account/player/attendance/daily-note/SelfQuery backend features remain No-Go pending separate auth/security design.
   - Updated Skland/account spec gate.

4. `05-28-hypergryph-verified-channel-install-parity`
   - Hardened Hypergryph package metadata validation for version, total size, split-pack URL, size, and MD5.
   - Confirmed `arknights_bilibili` uses independent `channel=2` / `sub_channel=2` identity.
   - Preserved RPC live metadata refetch before executable task planning.
   - Hid Hypergryph predownload package-page UI and improved unsupported-provider messaging.
   - Verified with live metadata probes, focused static gates, `dotnet build`, `build.ps1`, `git diff --check`, and Trellis check review.

5. `05-28-hypergryph-local-launcher-ux-parity`
   - Reviewed six Hypergryph GameBiz launcher UX paths, public links, HoYo-only controls, package gates, custom launch/configure flow, playtime/settings/screenshot behavior.
   - Fixed runtime screenshot capture folder naming so GameBiz-only Hypergryph screenshots use a verified executable-derived folder or `GameBiz.Value`, not a custom-launch helper process name.
   - Verified with focused matrix checks, `dotnet build`, `build.ps1`, `git diff --check`, and Trellis check review.

## Final Validation

- All child tasks were validated with `python ./.trellis/scripts/task.py validate` before archive.
- `python ./.trellis/scripts/task.py list` showed the parent at `[5/5 done]` before parent closeout.
- Latest full validation command for the final child task:
  - `powershell.exe -NoProfile -ExecutionPolicy Bypass -File "./build.ps1"`
  - Result: final native launcher build `已成功生成`, `0` warnings, `0` errors; managed publish emitted existing trim warnings only.
- Latest focused build commands for install/local UX tasks:
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal`
  - Result: passed with existing unrelated warnings and `0` errors.
- `git diff --check` on touched source/spec areas passed with only existing LF/CRLF warnings.
- Provider/security boundary audit remains satisfied:
  - No Hypergryph game was mapped to a HoYoPlay `GameId`.
  - No Hypergryph path reused HoYo notice/account/package/cloud APIs.
  - No token, Cookie, real device id, device secret, or private signature was introduced.
  - Hypergryph red-dot/cloud/repair/predownload/hardlink/Skland account/SelfQuery remain gated or No-Go unless future research proves official contracts.

## Parent Acceptance Audit

- HoYo baseline and Hypergryph current capabilities were inspected and recorded in this parent PRD.
- All actionable gaps were decomposed into child Trellis tasks and completed.
- Research-only gaps were resolved with Go/No-Go conclusions and spec updates.
- Implementation gaps were completed in child tasks with capability gates and verification records.
- No child task introduced an out-of-scope HoYoPlay identity/API reuse or unverified Hypergryph provider capability.
