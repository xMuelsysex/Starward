# Design: 明日方舟独立游戏公告窗口

## Status

Design and research gate defined through grill session. No product code should be written until the Research Gate C evidence is collected and a Go / No-Go conclusion is recorded.

## Problem Statement

P1 launcher feed already lets `arknights_cn` show Hypergryph banner/feed content and open item `jump_url` externally. This task is not a repeat of P1. It asks whether Starward can safely provide a dedicated Hypergryph announcement window analogous in placement to HoYo's game notice entry, without reusing any HoYo announcement implementation or assumptions.

## Current Code Facts

- HoYo notice window lives in `src/Starward/Features/GameLauncher/GameNoticeWindow.xaml(.cs)`.
- HoYo notice URL comes from `GameNoticeService.GetGameNoticeUrl` -> `GameNoticeClient.GetGameNoticeUrl`.
- HoYo notice red-dot calls `GameNoticeClient.IsNoticeAlertAsync` via `GameNoticeService.IsNoticeAlertAsync`.
- HoYo notice URL generation hard-codes `sdk.mihoyo.com` / `sdk.hoyoverse.com` game-specific announcement URLs.
- HoYo `GameNoticeWindow` injects miHoYo-specific JavaScript and font/background fixes.
- `GameBannerAndPost.UpdateGameNoticeAlertAsync` hides `Button_InGameNotices` when `CurrentGameId is null`.
- `arknights_cn` has `CurrentGameId == null`; therefore it currently does not enter HoYo notice or red-dot paths.
- P1 added `HypergryphLauncherContentService` for feed/banner conversion only.

## Design Principles

- Provider separation: Hypergryph announcement window must be separate from HoYo `GameNoticeWindow` and `GameNoticeClient`.
- Contract-first: do not enable UI unless a stable official Hypergryph URL contract is proven.
- KISS/YAGNI: if no stable window contract exists, do not create a fake or duplicate window.
- No account state: public URL only, no token/Cookie/device secret/private signature.
- No bridge simulation: do not emulate official launcher native bridge or inject JS.
- Preserve P1 behavior: feed item clicks continue to open externally.

## Decision Tree

```text
Start
 |
 |-- Research official launcher URL sources
 |     - get_url_config
 |     - get_announcement
 |     - official launcher web JS usage
 |     - limited public URL tests
 |
 |-- Is there a stable official announcement home / center URL?
 |     |-- No -> No-Go: keep P1 feed + external links; no window.
 |     +-- Yes
 |
 |-- Does URL satisfy Research Gate C?
 |     |-- No -> No-Go: document why; no window.
 |     +-- Yes
 |
 |-- Is implementation small and independent?
 |     |-- No -> document Go and split implementation task.
 |     +-- Yes -> implement minimal Hypergryph-specific service/window in this task.
```

## Evidence Source Priority

1. `batch_proxy get_url_config` response and official field names.
2. `batch_proxy get_announcement` response and current `jump_url` shapes.
3. Official launcher web JS usage: whether URLs are opened by native `openUrl`, embedded, or configured as announcement/news center URLs.
4. Limited public tests of candidate URL:
   - browser/HTTP accessibility;
   - WebView2 readability if implementation proceeds;
   - no token/Cookie/device/bridge dependency.

普通官网新闻页不能替代 launcher announcement window contract，除非该 URL 被官方 launcher config 或 official launcher JS 引用。

## Research Gate C

Implementation can begin only if the research report proves all of the following:

| Requirement | Required Evidence |
| --- | --- |
| Stable official announcement home/center URL | URL from `get_url_config`, launcher JS, or equivalent official launcher contract. |
| Public URL | `http/https`, no auth headers, no account cookies, no device secret. |
| Not a single-item fallback | URL is an announcement/news center, not “first announcement jump_url”. |
| WebView-compatible | Main content is readable without JS injection or native bridge. |
| Safe navigation boundary | Allowed hosts / URL patterns are concrete and narrow. |
| Safe fallback | Same URL can be opened externally if WebView fails. |

## If No-Go

No-Go is an acceptable completed outcome. The task should record:

- What was tested.
- What URL candidates were found.
- Why no candidate satisfies Research Gate C.
- That P1 feed + external browser opening remains the supported behavior.
- That `arknights_cn` continues to not use HoYo `GameNoticeWindow` / `GameNoticeClient`.

## If Go: Architecture Sketch

Only after Research Gate C passes:

### Service

Add a separate service instead of extending P1 feed service:

```csharp
internal sealed class HypergryphAnnouncementService
{
    Task<HypergryphAnnouncementEntry?> GetAnnouncementEntryAsync(GameBiz gameBiz, CancellationToken cancellationToken = default);
}

internal sealed record HypergryphAnnouncementEntry(Uri HomeUrl, IReadOnlySet<string> AllowedHosts);
```

Responsibilities:

- Resolve announcement home/center URL.
- Validate `http/https` and allowed host/pattern.
- Cache briefly if needed.
- Return `null` when contract is unavailable.

Do not put this into `HypergryphLauncherContentService`; feed display and announcement-window entry are separate capabilities.

### Window

Add a Hypergryph-specific window only if implementation remains small:

```text
src/Starward/Features/GameLauncher/HypergryphAnnouncementWindow.xaml
src/Starward/Features/GameLauncher/HypergryphAnnouncementWindow.xaml.cs
```

Window rules:

- WebView2 loads the verified `HomeUrl` directly.
- No `ExecuteScriptAsync`.
- No bridge simulation.
- `NavigationStarting`: allow only verified URL patterns in WebView; external-open other `http/https`; block non-`http/https`.
- `NewWindowRequested`: same rule as navigation.
- `NavigationCompleted` / WebView init failure / process failure: fallback to external browser for verified `HomeUrl`, then close.
- Same main window has only one instance; repeat clicks activate existing window.

### Entry Point

Visual placement:

- Put Hypergryph-specific entry at the same visual location as HoYo's notice button: right side of the “活动 / 公告 / 资讯” pivot header.
- Do not reuse `Button_InGameNotices` command or `OpenGameNoticeWindow` logic.
- Do not use `GameFeatureConfig.InGameNoticesWindow` for Arknights.
- Button is shown only when:
  - `CurrentGameBiz == GameBiz.arknights_cn`;
  - post groups exist (`banner-only` means no entry);
  - `HypergryphAnnouncementService` returns a valid entry.

## Explicit Non-Reuse

Do not call or depend on:

- `GameNoticeWindow` for Arknights.
- `GameNoticeService.GetGameNoticeUrl`.
- `GameNoticeClient.GetGameNoticeUrl`.
- `GameNoticeClient.IsNoticeAlertAsync`.
- HoYo SDK announcement URLs.
- HoYo UID/registry UID/game-record role resolution.
- `GameFeatureConfig.InGameNoticesWindow` to enable Arknights announcement window.

## Open Questions

None for design gate. Next action is evidence collection and research report.
