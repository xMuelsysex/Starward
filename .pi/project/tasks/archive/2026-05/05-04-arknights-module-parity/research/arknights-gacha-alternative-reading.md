# Research: Arknights gacha alternative reading

- Query: Can Starward obtain Arknights headhunting credentials from Hypergryph Account Center via WebView login, browser storage/cookies, or request interception instead of manual `x-account-token` / `x-role-token` entry?
- Scope: mixed
- Date: 2026-05-05

## Findings

### Files found

- `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs` - current Arknights Account Center API client and token header contract.
- `src/Starward/Features/Gacha/GachaLogPage.xaml.cs` - current user-facing Arknights sync entry point and manual credential dialog.
- `src/Starward/Features/Gacha/ArknightsGachaService.cs` - current token-based Arknights gacha sync, category persistence, paging, and import/export service.
- `src/Starward.Core/Gacha/GachaLogClient.cs` - existing HoYo local WebCache URL extraction pattern.
- `src/Starward/Features/Gacha/CloudGameGachaWindow.xaml.cs` - existing WebView HTML scraping pattern for cloud-game gacha URLs.
- `src/Starward/Features/GameRecord/LoginPage.xaml.cs` - existing WebView2 login pattern that clears/reads cookies through `CoreWebView2.CookieManager`.
- `src/Starward/Features/GameRecord/BBSWebBridge.xaml.cs` - existing WebView2 bridge pattern for injected cookies, JS calls, and HoYo record pages.
- `src/Starward/Features/Gacha/ZZZGachaService.cs` - existing ZZZ game-record sync pattern that reuses a stored game-record role/cookie.
- `src/Starward/Features/Gacha/ZZZGachaToolbox/ZZZGachaInfoWindow.xaml.cs` - existing WebView2 network interception pattern using `WebResourceResponseReceived` and request headers.

### Code patterns

- Arknights already uses the official Hypergryph Account Center origin, with `https://ak.hypergryph.com` as the `HttpClient.BaseAddress` (`src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:9`, `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:17`).
- Current API calls are `/user/api/inquiry/gacha/cate`, `/user/api/role/info`, and `/user/api/inquiry/gacha/history` (`src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:21`, `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:27`, `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:33`).
- The current Arknights client requires `x-account-token` and `x-role-token` on every request and sets the `Referer` to `/user/headhunting` (`src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:54`, `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:57`, `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:58`, `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:59`).
- The generic HoYo gacha cache path is URL-based, not token-header-based, and only knows Genshin/Star Rail/ZZZ web cache prefixes (`src/Starward.Core/Gacha/GachaLogClient.cs:114`, `src/Starward.Core/Gacha/GachaLogClient.cs:126`, `src/Starward.Core/Gacha/GachaLogClient.cs:171`). This does not map to Arknights Account Center.
- Arknights intentionally throws for generic gacha URL methods because its records use Account Center tokens (`src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:152`, `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:158`, `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:164`, `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs:170`).
- `GachaLogPage` currently asks for UID, `x-account-token`, and `x-role-token` in a `ContentDialog`, saves only the UID, and passes transient credentials to `ArknightsGachaService.GetGachaLogByAccountCenterAsync` (`src/Starward/Features/Gacha/GachaLogPage.xaml.cs:770`, `src/Starward/Features/Gacha/GachaLogPage.xaml.cs:778`, `src/Starward/Features/Gacha/GachaLogPage.xaml.cs:804`, `src/Starward/Features/Gacha/GachaLogPage.xaml.cs:824`, `src/Starward/Features/Gacha/GachaLogPage.xaml.cs:879`).
- `ArknightsGachaService` validates role-token ownership via `/role/info`, fetches dynamic categories, pages with `position` plus `gachaTs`, and persists categories/items (`src/Starward/Features/Gacha/ArknightsGachaService.cs:81`, `src/Starward/Features/Gacha/ArknightsGachaService.cs:91`, `src/Starward/Features/Gacha/ArknightsGachaService.cs:97`, `src/Starward/Features/Gacha/ArknightsGachaService.cs:123`, `src/Starward/Features/Gacha/ArknightsGachaService.cs:142`, `src/Starward/Features/Gacha/ArknightsGachaService.cs:177`, `src/Starward/Features/Gacha/ArknightsGachaService.cs:228`).
- `CloudGameGachaWindow` demonstrates a WebView user flow plus extraction from page content, but it only searches known HoYo gacha URLs in HTML and would not see Arknights request headers (`src/Starward/Features/Gacha/CloudGameGachaWindow.xaml.cs:69`, `src/Starward/Features/Gacha/CloudGameGachaWindow.xaml.cs:73`, `src/Starward/Features/Gacha/CloudGameGachaWindow.xaml.cs:78`, `src/Starward/Features/Gacha/CloudGameGachaWindow.xaml.cs:103`).
- `LoginPage` demonstrates the closest existing login UI: initialize WebView2, clear cookies for the target site, navigate, then read cookies when the user clicks finish (`src/Starward/Features/GameRecord/LoginPage.xaml.cs:72`, `src/Starward/Features/GameRecord/LoginPage.xaml.cs:76`, `src/Starward/Features/GameRecord/LoginPage.xaml.cs:78`, `src/Starward/Features/GameRecord/LoginPage.xaml.cs:85`, `src/Starward/Features/GameRecord/LoginPage.xaml.cs:230`, `src/Starward/Features/GameRecord/LoginPage.xaml.cs:235`).
- `BBSWebBridge` shows Starward's established WebView2 bridge style: ensure CoreWebView2, set UA, attach navigation/DOM/message handlers, inject cookies, and respond to JS bridge calls (`src/Starward/Features/GameRecord/BBSWebBridge.xaml.cs:115`, `src/Starward/Features/GameRecord/BBSWebBridge.xaml.cs:131`, `src/Starward/Features/GameRecord/BBSWebBridge.xaml.cs:133`, `src/Starward/Features/GameRecord/BBSWebBridge.xaml.cs:135`, `src/Starward/Features/GameRecord/BBSWebBridge.xaml.cs:164`, `src/Starward/Features/GameRecord/BBSWebBridge.xaml.cs:173`, `src/Starward/Features/GameRecord/BBSWebBridge.xaml.cs:238`, `src/Starward/Features/GameRecord/BBSWebBridge.xaml.cs:310`).
- `ZZZGachaInfoWindow` is the most relevant request-inspection precedent: it attaches `CoreWebView2.WebResourceResponseReceived`, filters URLs, and reads `args.Request.Headers` including `Cookie` (`src/Starward/Features/Gacha/ZZZGachaToolbox/ZZZGachaInfoWindow.xaml.cs:69`, `src/Starward/Features/Gacha/ZZZGachaToolbox/ZZZGachaInfoWindow.xaml.cs:72`, `src/Starward/Features/Gacha/ZZZGachaToolbox/ZZZGachaInfoWindow.xaml.cs:152`, `src/Starward/Features/Gacha/ZZZGachaToolbox/ZZZGachaInfoWindow.xaml.cs:156`, `src/Starward/Features/Gacha/ZZZGachaToolbox/ZZZGachaInfoWindow.xaml.cs:161`, `src/Starward/Features/Gacha/ZZZGachaToolbox/ZZZGachaInfoWindow.xaml.cs:174`).
- `ZZZGachaService.GetGachaLogByGameRecordAsync` is a useful comparison point for reusing an already authenticated official account surface, but it depends on HoYo `GameRecordRole` cookies and `GameRecordService`; Arknights has no parallel game-record service in this repo (`src/Starward/Features/Gacha/ZZZGachaService.cs:36`, `src/Starward/Features/Gacha/ZZZGachaService.cs:40`, `src/Starward/Features/Gacha/ZZZGachaService.cs:136`, `src/Starward/Features/Gacha/ZZZGachaService.cs:187`).

### External references

- Official Account Center page: `https://ak.hypergryph.com/user/headhunting`
  - Live read on 2026-05-05 returned a 200 HTML page titled `个人中心-明日方舟 | 鹰角网络`.
  - The page loads `https://web.hycdn.cn/arknights/user/index.842215.js` and identifies itself as the Arknights personal/account center.
- Official unauthenticated API probes:
  - `https://ak.hypergryph.com/user/api/role/info`
  - `https://ak.hypergryph.com/user/api/inquiry/gacha/cate?uid=1`
  - `https://ak.hypergryph.com/user/api/inquiry/gacha/history?uid=1&category=1&size=10`
  - All returned HTTP 401 with JSON indicating not logged in and cleared `ak-user-center`, which confirms cookies/session state alone are not enough for Starward's `HttpClient`; the official page adds auth headers before API calls.
- Official page bundle inspection:
  - The current bundle contains `x-account-token` and `x-role-token`.
  - It creates an axios-style request client with base path `/user`, then calls `/api/inquiry/gacha/cate` and `/api/inquiry/gacha/history`.
  - The request interceptor obtains the account token from an Account SDK call and places it in the account-token header.
  - Role metadata is stored under `ONE_ACCOUNT_ROLE_META` in `localStorage`; the stored object includes `token`, `verifier`, and `channel`, and the interceptor places its token in the role-token header.
  - The headhunting page text states the visible retention/delay rule: 90 days of records, with possible 30 minute delay.

### Feasibility comparison

- WebCache URL extraction is not viable for Arknights. The current `GachaLogClient.GetGachaUrlFromWebCache` pattern depends on game-local Chromium cache files and long gacha URLs for HoYo games; Arknights Account Center uses web-session-derived headers instead.
- Cookie-only reading is not sufficient. `LoginPage` can collect cookies, but the Arknights APIs reject unauthenticated direct calls without the account/role headers. Cookies may be part of the official SDK login state, but Starward still needs the generated header values.
- Direct localStorage/sessionStorage extraction is partially viable. `x-role-token` can likely be obtained from `localStorage["ONE_ACCOUNT_ROLE_META"]` or its site-scoped variant after role selection, but `x-account-token` was not found as a plain local/session storage value in the current bundle. Extracting it would require calling private official SDK APIs from page JavaScript, which is less stable than request capture.
- Request interception is the strongest fit. After the user logs in and opens the headhunting page, the official page itself sends requests with `x-account-token`, `x-role-token`, and `uid`; a Starward WebView2 window can capture those request headers and query parameters, then reuse the existing `ArknightsGachaCredentials` and `ArknightsGachaService` paths.
- The closest Starward precedent is `ZZZGachaInfoWindow`, not `CloudGameGachaWindow`: use WebView2 network events and inspect request headers rather than scraping HTML.

### Suggested implementation shape

- Add an Arknights-specific WebView2 helper/window from the gacha page, launched from the current Arknights sync command before or beside the manual dialog.
- Navigate to `https://ak.hypergryph.com/user/headhunting`.
- Attach `CoreWebView2.WebResourceResponseReceived` or `WebResourceRequested` after `EnsureCoreWebView2Async`.
- Filter requests whose absolute path ends with `/user/api/inquiry/gacha/cate` or `/user/api/inquiry/gacha/history`.
- Read `x-account-token`, `x-role-token`, and `uid` from `args.Request.Headers` and the request query string.
- Optionally validate by calling the existing `ArknightsGachaClient.GetRoleInfoAsync` before starting a full sync; the service already performs this validation.
- Keep the current manual credential dialog as fallback for environments where WebView2, official login, or future page changes block capture.
- Do not persist either token; preserve the current behavior where only the UID is stored.

### Related specs

- `.pi/project/spec/backend/error-handling.md` - user-visible auth/network failures should be logged and surfaced; broad silent failure is not appropriate for sync.
- `.pi/project/spec/backend/logging.md` - use `ILogger<T>` in feature services/windows for diagnostic errors.
- `.pi/project/spec/backend/environment.md` - WebView2 data folder behavior is an app-wide environment concern; do not introduce a separate unmanaged WebView profile without a reason.
- `.pi/project/spec/shared/code-quality.md` - follow existing C# and WebView2 patterns; Windows build verification from WSL should use Windows-local tooling/copy when practical.
- `.pi/project/spec/guides/pre-implementation-checklist.md` - search existing service/window patterns before adding a new helper.
- `.pi/project/tasks/05-04-arknights-module-parity/prd.md` - Arknights parity should avoid misleading HoYo-specific features and keep unsupported launcher/game-record flows out of scope.

## Caveats / Not Found

- No official public developer documentation for these Arknights Account Center APIs was found during this pass; the strongest external evidence is the live official page, its current JS bundle, and live unauthenticated API responses.
- The official JS bundle filename and minified internals are versioned implementation details. Header names and endpoint paths are observable, but any implementation that calls private JS SDK methods directly would be brittle.
- Browser request capture still depends on the user completing official login/role selection in WebView2 and on the official page issuing a headhunting API request. Keep manual token entry as a fallback.
- Initial sub-agent attempts did not inherit the active task context, so the research write target was specified explicitly as `.pi/project/tasks/05-04-arknights-module-parity`.
