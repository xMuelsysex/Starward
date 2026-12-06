# Implement Plan: 明日方舟独立游戏公告窗口

## Current Phase

Phase 1: research only. Do not write product code until the research report gives a Go conclusion for Research Gate C.

## Phase 1 - Collect Official Launcher Evidence

1. Review existing P1 implementation and archived task:
   - `src/Starward.Core/Hypergryph/HypergryphClient.cs`
   - `src/Starward.Core/Hypergryph/HypergryphLauncherContent.cs`
   - `src/Starward/Features/GameLauncher/HypergryphLauncherContentService.cs`
   - `.pi/project/tasks/archive/2026-05/05-20-arknights-hypergryph-launcher-feed/`
2. Use a temporary public request to inspect `batch_proxy get_url_config`.
   - Do not add product code yet.
   - Do not send token/Cookie/device secret/real device id.
   - Keep request count low.
3. Inspect current `get_announcement` data shape and candidate `jump_url` domains.
4. Inspect historical official launcher web evidence if available:
   - whether URL config is used for a news/announcement center;
   - whether official launcher uses `openUrl` externally;
   - whether native bridge is required.

## Phase 2 - Research Report

Create:

```text
.pi/project/tasks/05-21-arknights-in-game-announcement-window/research/announcement-window-contract.md
```

The report must include:

- Request payloads used for public research.
- Response field summary for `get_url_config`.
- Response field summary for `get_announcement`.
- Candidate announcement home / center URLs.
- URL source for each candidate.
- Whether each candidate is a global announcement center or only a single announcement item.
- Public accessibility result.
- Whether account token/Cookie/device secret/private signature is required.
- Whether native bridge / JS injection is required for reading.
- Allowed host / URL pattern if Go.
- Final Go / No-Go conclusion.

## Phase 3 - Go / No-Go Decision

### No-Go

If no candidate satisfies Research Gate C:

- Update `research/announcement-window-contract.md` with No-Go.
- Update `prd.md` or append a completion note if needed.
- Do not implement a window.
- Keep P1 feed + external browser opening as the supported behavior.
- Confirm `arknights_cn` still does not use HoYo notice paths.

### Go

If a candidate satisfies Research Gate C:

- Add or update `design.md` with concrete URL pattern and architecture.
- Proceed only if implementation remains small and independent.
- If implementation is larger than expected, split a follow-up implementation task.

## Phase 4 - Minimal Implementation Only If Go

Allowed product code changes if Go:

- Add `HypergryphAnnouncementService` for URL resolution and allowed pattern validation.
- Add `HypergryphAnnouncementWindow` for WebView2 direct loading.
- Add a Hypergryph-specific right-header button in `GameBannerAndPost`, visually aligned with HoYo's notice entry.
- Keep P1 feed item click behavior external.

Implementation constraints:

- Do not modify `GameNoticeWindow` for Arknights.
- Do not call `GameNoticeService` / `GameNoticeClient`.
- Do not enable `GameFeatureConfig.InGameNoticesWindow` for Arknights.
- Do not inject JavaScript.
- Do not simulate native bridge.
- Do not request or persist token/Cookie/device secret/private signature.
- Do not show the entry when banner-only (`HasPostGroups == false`).
- Do not fallback to opening first announcement item.
- Same main window may have at most one Hypergryph announcement window.

## Validation Plan

Always validate docs/research:

```bash
rg "GameNoticeWindow|GameNoticeClient|InGameNoticesWindow" ".pi/project/tasks/05-21-arknights-in-game-announcement-window" -n
```

If product code is implemented:

```powershell
./build.ps1 -Architecture x64
```

Also verify:

- `arknights_cn` does not call HoYo `GetGameNoticeUrl` / `IsNoticeAlertAsync`.
- HoYo games still open existing `GameNoticeWindow` and red-dot behavior remains unchanged.
- The Hypergryph button is hidden when no post groups exist.
- The Hypergryph button is hidden when announcement home URL is unavailable.
- WebView navigation respects allowed URL pattern.
- Non-`http/https` URLs are blocked.
- External links open in the system browser.
