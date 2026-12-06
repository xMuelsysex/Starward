# Research: Arknights CN headhunting API

- Query: Research the official Arknights CN user-center headhunting APIs enough for a Starward implementation that avoids unsafe reverse engineering: endpoint URLs, auth headers/tokens, request/response JSON shape from the public web bundle, category fields, pagination fields, uid/role-token relationship, and retention constraints.
- Scope: mixed
- Date: 2026-05-03

## Findings

### Files found

- `src/Starward.Core/Gacha/GachaLogClient.cs` - shared HoYo-style gacha client; current URL discovery and API wrapper model are not compatible with Arknights account-center APIs.
- `src/Starward.Core/Gacha/GachaLogItem.cs` - shared persisted gacha item shape expects HoYo fields like `id`, `gacha_type`, `rank_type`, `time`, `item_id`, and `lang`.
- `src/Starward.Core/Gacha/GachaLogQuery.cs` - shared query model serializes HoYo `gacha_type/page/size/end_id` or ZZZ `real_gacha_type/page/size/end_id`, not Arknights `category/pos/gachaTs/size`.
- `src/Starward/Features/Gacha/GachaLogService.cs` - shared service assumes a gacha URL can identify a UID and then pages by HoYo gacha log IDs.
- `src/Starward/Features/Gacha/GachaLogPage.xaml.cs` - Arknights gacha UI is currently disabled with an unsupported-account-center-auth message.
- `.pi/project/tasks/05-03-adapt-arknights-game-frameworks/research/arknights-gacha-settings.md` - previous broader research on Arknights settings/gacha/launcher constraints.

### Code patterns

- Existing HoYo endpoints are hard-coded as public-operation gacha APIs in `src/Starward.Core/Gacha/GachaLogClient.cs:19`, `src/Starward.Core/Gacha/GachaLogClient.cs:29`, and `src/Starward.Core/Gacha/GachaLogClient.cs:38`.
- HoYo URL discovery reads game-local Chromium cache files in `GachaLogClient.GetGachaUrlFromWebCache()` at `src/Starward.Core/Gacha/GachaLogClient.cs:114` through `src/Starward.Core/Gacha/GachaLogClient.cs:121`; Arknights official user center does not expose this flow.
- `GachaLogClient.GetGachaCacheFilePath()` only knows HoYo game cache paths and throws for unknown regions at `src/Starward.Core/Gacha/GachaLogClient.cs:126` through `src/Starward.Core/Gacha/GachaLogClient.cs:167`.
- `GachaLogClient.GetGachaUrlPattern()` only recognizes HoYo event page prefixes and throws for unknown regions at `src/Starward.Core/Gacha/GachaLogClient.cs:171` through `src/Starward.Core/Gacha/GachaLogClient.cs:182`.
- Shared `CommonGetAsync<T>()` expects a `miHoYoApiWrapper<T>` with HoYo retcode semantics at `src/Starward.Core/Gacha/GachaLogClient.cs:196` through `src/Starward.Core/Gacha/GachaLogClient.cs:209`; Arknights user-center errors use different fields such as `message`, `reason`, `code`, `msg`, and `statusCode`.
- Shared persisted gacha fields are HoYo-shaped at `src/Starward.Core/Gacha/GachaLogItem.cs:9` through `src/Starward.Core/Gacha/GachaLogItem.cs:53`; Arknights official records expose `poolName`, `charName`, `gachaTs`, `rarity`, `isNew`, and `pos`.
- `GachaLogQuery.ToString()` emits `gacha_type/page/size/end_id` or `real_gacha_type/page/size/end_id` at `src/Starward.Core/Gacha/GachaLogQuery.cs:27` through `src/Starward.Core/Gacha/GachaLogQuery.cs:36`; a dedicated Arknights query type is needed if import is implemented.
- `GachaLogService.GetGachaLogText()` already names Arknights as "Headhunting Records" at `src/Starward/Features/Gacha/GachaLogService.cs:47` through `src/Starward/Features/Gacha/GachaLogService.cs:56`.
- `GachaLogService.GetUidFromGachaLogUrl()` stores URL-based UID auth material in `GachaLogUrl` at `src/Starward/Features/Gacha/GachaLogService.cs:101` through `src/Starward/Features/Gacha/GachaLogService.cs:109`; Arknights has no equivalent gacha-log URL token in the official bundle.
- `GachaLogService.GetGachaLogAsync()` assumes "getting UID from URL", optional `endId`, and importing returned records at `src/Starward/Features/Gacha/GachaLogService.cs:126` through `src/Starward/Features/Gacha/GachaLogService.cs:158`; Arknights would need a token/role-based service path.
- `GachaLogPage.OnNavigatedTo()` currently sets `IsGachaLogSupported = false` for Arknights and shows an account-center-auth unsupported message at `src/Starward/Features/Gacha/GachaLogPage.xaml.cs:89` through `src/Starward/Features/Gacha/GachaLogPage.xaml.cs:94`.

### External references

- Official page: `https://ak.hypergryph.com/user/inquiryGacha`
  - Fetch on 2026-05-03 returned the official personal-center shell with title `个人中心-明日方舟 | 鹰角网络`.
  - The page loads `https://web.hycdn.cn/arknights/user/index.842215.js` and `https://web.hycdn.cn/arknights/user/index.0fc494.css`.
- Official bundle: `https://web.hycdn.cn/arknights/user/index.842215.js`
  - The sourcemap URL named by the bundle, `https://web.hycdn.cn/arknights/user/index.842215.js.map`, returned HTTP 404, so findings are from the minified public bundle.
  - The bundle sets an Axios-like API client base URL to `/user`, then defines `MB="/api/inquiry"`.
  - It defines user-center API methods for:
    - `GET /user/api/inquiry/diamond`
    - `GET /user/api/inquiry/gacha/cate`
    - `GET /user/api/inquiry/gacha/history`
  - It defines role helper APIs under `/user/api/role`:
    - `POST /user/api/role/login`
    - `GET /user/api/role/info`
- Verified unauthenticated API behavior:
  - `GET https://ak.hypergryph.com/user/api/inquiry/gacha/history?uid=0&category=0&size=10` returns HTTP 401 with `{"message":"未登录","reason":"UN_LOGIN"}`.
  - `GET https://ak.hypergryph.com/user/api/inquiry/gacha/cate?uid=0` returns the same unauthenticated error.

### Official request model inferred from public bundle

- The bundle uses `GET /user/api/inquiry/gacha/cate` with query params:
  - `uid`: role UID, serialized as a string.
- The bundle uses `GET /user/api/inquiry/gacha/history` with query params:
  - Initial/current-category request: `uid`, `category`, `size`.
  - Next-page request: `uid`, `category`, `pos`, `gachaTs`, `size`.
  - `size` is `10` in the official page.
- The official page stores page cursors per page number in a `Map`, then uses the previous page's last record `pos` and `gachaTs` when moving backward/forward. This is cursor pagination, not offset/page pagination.
- The official page sets the current category to the first category returned by `gacha/cate`; category IDs and labels are not hard-coded in the bundle.

### Official response shape inferred from public bundle

- The API client response interceptor returns response body data directly for success. For errors, it normalizes to:
  - `code`: `response.data.code`, `response.data.statusCode`, HTTP status, or `-1`.
  - `msg`: `response.data.msg`, `response.data.message`, HTTP status text, or a generic request error.
- `gacha/cate` success is consumed as:
  - `data`: array.
  - each category has at least `id` and `name`.
  - the page selects `data[0].id` as the default category when present.
- `gacha/history` success is consumed as:
  - `data.list`: array of records.
  - `data.hasMore`: boolean used to enable/disable next-page navigation.
  - each record has at least:
    - `poolName`: displayed as the headhunting pool.
    - `charName`: displayed as the obtained operator.
    - `gachaTs`: Unix timestamp in milliseconds; the page divides by `1000` for display formatting.
    - `rarity`: numeric rarity; the official page styles `5`, `4`, and `3` specially.
    - `isNew`: boolean flag for the "new" marker.
    - `pos`: cursor for subsequent requests.

### Auth and UID/role-token relationship

- The official page loads the Hypergryph web SDK from `https://web.hycdn.cn/hg_web_sdk/lib/sdk.entry.js`.
- The API client request interceptor adds:
  - `x-account-token`: from `HG` SDK `Account.API.getToken()` or `GL` SDK `user.API.getToken()`.
  - `x-role-token`: from role metadata stored in browser `localStorage`.
- Role metadata is stored under `ONE_ACCOUNT_ROLE_META` or `ONE_ACCOUNT_ROLE_META:<site-path>` as JSON containing at least `token`, `verifier`, and `channel`.
- Account role selection uses the SDK role selector for `gameCode: "ak"` with `tokenType: "u8Token"`.
- After role selection, the page posts the selected token to `/user/api/role/login`. It then fetches `/user/api/role/info` with header `x-role-token: <role token>`.
- `/user/api/role/info` success is consumed as role/account data with at least:
  - `uid`: game UID.
  - `name`: role name.
  - `channelId`: used to distinguish Hypergryph official and Bilibili channels in the UI.
- The role token and UID are bound by server-side role info; implementation must not ask users to manually pair arbitrary UIDs and role tokens without verifying `/user/api/role/info`.

### Retention and delay constraints

- The official headhunting page displays a retention/delay note: records are queryable for 90 days, and results may be delayed by 30 minutes.
- This is stricter and differently worded than Starward's current HoYo-oriented "last 6 months" empty-record message.

### Implementation implications

- Do not adapt Arknights by adding `GameBiz.arknights_cn` to existing HoYo `GachaLogClient` URL scanning. Official Arknights history is token/role based, not authkey-URL based.
- Do not reuse `GachaLogQuery` for Arknights. A dedicated query model should represent `uid`, `category`, `pos`, `gachaTs`, and `size`.
- Do not store Arknights role tokens in the existing `GachaLogUrl` table as if they were HoYo auth URLs. The security semantics and expiry behavior differ.
- A first safe implementation can expose read-only import only after an explicit Hypergryph account/role-token acquisition design exists. Until then, keep Arknights gacha hidden/disabled or show a clear unsupported message.
- If implemented, map official records into Starward's persisted gacha schema explicitly:
  - `Uid` from verified role info.
  - `GachaType` from official category `id`.
  - `Name` from `charName`.
  - `RankType` likely from `rarity + 1` if Starward wants HoYo-style 3/4/5/6-star parity; confirm against UI/stat expectations before committing this mapping.
  - `Time` from `gachaTs` milliseconds.
  - `Id` cannot be assumed from `pos` without validation; `pos` is a cursor field and may need a separate Arknights-specific persisted key or deterministic synthetic ID.

### Related specs

- `.pi/project/spec/backend/index.md` - backend/service, API wrapper, error handling, logging, and persistence guidance.
- `.pi/project/spec/backend/pagination.md` - relevant because Arknights uses cursor pagination with `pos/gachaTs/hasMore`.
- `.pi/project/spec/backend/database.md` - relevant if adding Arknights-specific persisted fields or tables.
- `.pi/project/spec/guides/cross-layer-thinking-guide.md` - relevant because auth, UI, service, and persistence behavior cross layers.
- `.pi/project/spec/guides/semantic-change-checklist.md` - relevant for mapping `rarity`, `pos`, timestamps, and token storage semantics.
- `.pi/project/tasks/05-03-adapt-arknights-game-frameworks/research/arknights-gacha-settings.md` - companion research covering broader launcher/settings constraints.

## Caveats / Not Found

- No active Trellis task was set in this session (`task.py current --source` reported none); this file was written to the task directory explicitly provided by the caller.
- Authenticated category IDs and labels were not captured because no Hypergryph account or role token was used. The public bundle shows category fields `id` and `name`, but current IDs/labels must be fetched from `gacha/cate` at runtime.
- Authenticated success payloads were inferred from the official public bundle's property access patterns, not captured from a live authenticated response.
- The official source map is not publicly available at the bundle's `sourceMappingURL`, so exact original source filenames/line numbers were not available.
- Role/account SDK internals were only inspected enough to identify supported official flows and headers. Do not bypass the official login/role-selection flow or scrape private tokens from a user's browser profile without explicit design and consent.
