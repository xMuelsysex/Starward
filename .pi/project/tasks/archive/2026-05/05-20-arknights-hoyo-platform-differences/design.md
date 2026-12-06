# Design: 明日方舟 / Hypergryph 与米哈游 / HoYoPlay 能力差异矩阵

## Status

Completed. This document records the cross-platform capability matrix and follow-up task split. The P1 launcher feed follow-up has also been implemented and archived.

2026-05-20 update:

- P1 child task `05-20-arknights-hypergryph-launcher-feed` is completed and archived under `.pi/project/tasks/archive/2026-05/`.
- Implementation commit: `60f973d feat: add Hypergryph launcher feed`.
- The matrix below now reflects that `arknights_cn` has launcher banner/feed support through a Hypergryph-specific provider, while HoYo in-game notices/red-dot paths remain disabled.

## Design Principles

- Keep HoYoPlay and Hypergryph provider identities separate.
- Use `GameBiz` as the Starward persistent identity; use provider-specific identity only inside provider boundaries.
- Do not pass Hypergryph games into HoYoPlay `GameId` / `LauncherId` / GameNotice / Hyperion / HoYoLAB paths.
- Do not enable a feature unless there is an official/public/local contract for that platform.
- Prefer safe public or local read-only capabilities before account-bound capabilities.
- Avoid token/Cookie/device-secret persistence for Hypergryph features.

## Target Scope

- Primary target: `arknights_cn`.
- Future/unverified placeholders: `arknights_global`, `arknights_bilibili`, `endfield_cn`, `endfield_global`, `endfield_bilibili`.
- Placeholder entries must remain disabled for package management and account-bound features until their own contracts are verified.

## Capability Matrix

| Domain | Current HoYo / HoYoPlay implementation | Current `arknights_cn` state | Evidence for Hypergryph / Arknights | UI reuse | Service/provider reuse | Safety / privacy boundary | Priority / recommendation |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Launcher banner / news / announcement feed | `GameBannerAndPost` calls `HoYoPlayService.GetGameContentAsync(CurrentGameId)` and renders `GameContent.Banners` / `GameContent.Posts` for HoYoPlay-backed games. | Supported for `arknights_cn` through `HypergryphLauncherContentService` when `CurrentGameId` is null and `CurrentGameBiz` is Arknights; banner-only feed is supported. | Prior research and P1 implementation verified `launcher.hypergryph.com/api/proxy/web/batch_proxy` supports `get_banner`, `get_announcement`, observed `proxy_rsps` / `*_rsp` / `tabs` response fields. | Reuses `GameBannerAndPost` layout with Hypergryph-to-display conversion. | Uses Hypergryph-specific client/provider; does not call HoYoPlay service for Arknights. | Public launcher content only; no account token; external links limited to public URLs. | Completed in P1 (`60f973d`); red dot/window remain out of scope. |
| In-game announcement window | `GameNoticeWindow` opens miHoYo/HoYo SDK announcement WebView URL from `GameNoticeClient.GetGameNoticeUrl`. | Disabled: `InGameNoticesWindow = false`. | Hypergryph feed evidence exists, but no Starward-compatible dedicated announcement WebView contract yet. | Do not reuse `GameNoticeWindow` directly; it injects miHoYo-specific JS. | Needs independent Hypergryph window/service if ever implemented. | No WebView JS injection unless justified by official page contract; no account data. | Future P2 after feed; not P1. |
| Red dot / unread notice | `GameNoticeClient.IsNoticeAlertAsync` calls miHoYo `getAlertAnn` with UID. | Disabled. | No verified Hypergryph unread/alert contract. | Existing red-dot UI can be reused only after provider-neutral alert contract exists. | Needs independent provider; cannot use HoYo `getAlertAnn`. | Do not infer unread state from account or scrape private state. | P3 / do not implement until official stable contract. |
| Package install/update/view | HoYoPlay package APIs via `HoYoPlayService` / RPC install pipeline. | `HypergryphGameId` has verified package/package-view contract for `arknights_cn`; `HypergryphClient.GetLatestGameAsync` uses official `api/game/get_latest`; install dialog maps to `GamePackage`. | Official latest package endpoint and split package metadata verified in prior research/current code. | Existing install dialog and RPC progress can be reused through provider-specific conversion. | Existing task pipeline reused; metadata source is Hypergryph-specific. | Use official endpoint URLs, verify package MD5; do not hard-code CDN URLs. | Already supported/keep guarded; document as supported for `arknights_cn` only. |
| Repair | HoYoPlay supports repair where package/check manifests exist. | `HasVerifiedRepairContract = false`; `CanRepairGame` false for Hypergryph. | Hypergryph package response includes file manifest URL/MD5, but repair file-level contract not implemented/verified enough. | Existing repair UI only after real contract. | Needs Hypergryph file manifest parser/checker. | Repair must be real hash/file repair, not full redownload disguised as repair. | P2/P3 research after package hardening. |
| Predownload | HoYoPlay predownload from package/branch metadata. | `HasVerifiedPredownloadContract = false`; `CanPreDownloadGame` false. | Current observed `patch` is null; no verified future/staged metadata. | Existing predownload UI only after contract. | Needs Hypergryph predownload contract. | Do not invent staged package behavior. | P3 / unsupported until verified. |
| Direct launch | HoYoPlay uses game config/exe; CN auth ticket optional. | `GetGameExeName(arknights_cn)` returns `Arknights.exe`; direct launch allowed for Hypergryph only with custom launch enabled. | Local executable name exists in code; package install writes config. | Existing start button flow partly reusable. | Hypergryph custom launch/start path; not HoYo auth. | Do not implement game login auth ticket. | Supported where install/custom launch configured; keep capability-gated. |
| Login / account switcher / auth ticket | `LoginPage` for miHoYo/HoYoLAB cookies; `GameAuthLoginService` creates CN auth ticket from stoken/mid/device_fp; account switcher gated by feature config. | `SupportGameAccountSwitcher = false`; no Hypergryph auth ticket path. | Arknights gacha WebView can capture Account Center request credentials only for active sync, but no persistent login/account switch contract. | Do not reuse account switcher/auth-ticket UI. | Needs separate research for Account Center role/UID discovery only. | No game login authorization, auto account switch, token/Cookie persistence, device secrets, private signatures. | Low-priority safety research only. |
| Gacha / headhunting records | HoYo games use local WebCache authkey or game-record API paths depending game. | Supported through `ArknightsGachaService` with Account Center WebView/manual token input; Arknights-specific record model. | Official Account Center endpoints verified; not HoYo WebCache authkey. | Existing gacha UI reused with Arknights branches. | Dedicated Arknights client/service; no HoYo gacha client reuse. | Tokens only transient; do not log/save x-account-token/x-role-token/Cookie. | Supported; keep isolated and documented. |
| Game record / battle chronicle | `GameRecordService` uses `HyperionClient` / `HoyolabClient`; role/cookie model is miHoYo/HoYoLAB. | Page disabled. | No Hypergryph battle record contract in repository. | Existing GameRecord UI is too HoYo-specific for direct reuse. | Needs new provider and role model if official contract found. | Depends on safe account/role discovery; no private token persistence. | Low-priority research candidate; no standalone task now. |
| Daily note | `DailyNoteButton` branches for BH3/Genshin/StarRail/ZZZ models and APIs. | `SupportDailyNote = false`. | No Hypergryph daily note contract. | Existing button shell maybe reusable only after provider-neutral daily-note model exists. | Needs Hypergryph official API/client if available. | Account-bound; privacy-sensitive. | Low-priority research candidate; depends on account contract. |
| SelfQuery | `SelfQueryPage` supports Genshin/StarRail/ZZZ query types and tables. | Page disabled. | No Arknights self-query contract. | Existing page too game-specific. | Needs independent provider/data model. | Account-bound; likely sensitive. | Low-priority research candidate; no task now. |
| Settings / registry / config | `GameSettingService` writes HoYo Unity registry keys; settings page gates resolution/language/graphics by game. | `GameSettingPage` open; only basic Starward settings effectively available; resolution/language not enabled for Arknights. | Prior research says Arknights Windows registry/config contract is unverified. | Settings page can keep base settings; game settings require new gates. | Do not reuse HoYo registry writer. | Never write `HKEY_CURRENT_USER` fallback; require sample and rollback. | P2/P3 research, below announcement/screenshots. |
| Screenshots / screenshot management | `ScreenshotPage` scans Starward screenshot folder, external folders, and HoYo in-game screenshot paths. | Page disabled. `Arknights.exe` known, but in-game screenshot path unknown. | No repo evidence for Arknights in-game screenshot directory. | Reuse screenshot UI for Starward capture folder and external folders. | Minimal service changes; avoid HoYoPlay config dependency. | Local files only; do not delete without existing confirmations. | P2: basic screenshot management; P2-B research in-game dir. |
| Cloud game | Feature config supports for selected HoYo games. | `SupportCloudGame = false`. | No Hypergryph cloud-game Starward contract. | No reuse. | Needs separate product/official contract. | Avoid web login/token flows. | Unsupported; low priority. |
| Hard link | HoYo install supports hardlink for selected games. | `SupportHardLink = false`. | Prior Hypergryph PRD excluded hardlinks first phase. | Existing hardlink UI hidden. | Needs package/storage validation. | Avoid data corruption. | Unsupported unless later proven safe. |
| Channels / global / Bilibili / Endfield | HoYo has multiple verified game IDs/launcher IDs. | GameBiz values exist, but only `arknights_cn` has verified package contract. | `HypergryphGameId.IsKnownGameBiz` marks placeholders; `FromGameBiz` only maps `arknights_cn`. | Selector can show entries, but feature gates must stay false. | Needs per-channel identity/provider contracts. | Do not copy CN endpoints to other channels. | Future placeholders only. |
| Local UID / role discovery | HoYo notices and records use GameRecord roles or registry last UID. | Only gacha UID convenience is stored; no general Arknights role model. | Account Center role endpoints implied by gacha credentials, but safe general role discovery not designed. | Existing role selector not reusable without provider-neutral model. | Needs Hypergryph Account Center research. | Store only UID/nickname if allowed; no tokens/Cookies. | Low-priority research task. |
| Visual assets / background / thumbnail | HoYoPlay provides game info/background/content. | Static Arknights icon/background/thumbnail exist; Hypergryph official background API previously verified. | `get_main_bg_image` returns official launcher background; assets under Hypergryph CDN. | Existing background cache pattern can be reused. | Needs Hypergryph content/background provider. | Public assets only. | Partially supported; align with feed provider. |
| Logs / cache / official launcher local files | HoYo paths use registry/launcher configs. | Hypergryph local logs/cache were researched for package/content evidence; no runtime dependency should require private local blobs. | Local launcher logs/configs exist, some encrypted/binary. | No user-facing UI by default. | Prefer official public endpoints over parsing local encrypted data. | Redact device/local identifiers; do not depend on proprietary blobs. | Research evidence only, not runtime source unless necessary. |

## Follow-up Task Split

### P1: Hypergryph launcher feed for Arknights CN

Scope:

- Fetch official public launcher content for `arknights_cn` from `batch_proxy`.
- Show banner/news/announcement feed in launcher area.
- Open links externally through system/browser.
- Cache briefly, similar to HoYoPlay content cache.

Out of scope:

- Red dot/unread state.
- Independent announcement WebView/window.
- Account-bound or personalized content.
- HoYoPlay `GameId` / `LauncherId` reuse.

### P2: Arknights screenshot management basic support

Scope:

- Enable screenshot page for `arknights_cn` using Starward screenshot folder named from `Arknights.exe`.
- Allow user external screenshot folders.
- Keep existing image viewer/management behavior.

Out of scope:

- Auto-detect Arknights in-game screenshot folder until real sample/official/local evidence exists.

### P2/P3: Arknights settings contract research

Scope:

- Verify Windows registry/config location for Arknights PC settings.
- Read-only first; write only with proven key, backup/rollback plan, and capability gate.

Out of scope:

- Guessing Unity registry key names.
- Writing through `HKEY_CURRENT_USER` fallback.

### Low priority: Hypergryph Account Center role/UID discovery research

Scope:

- Explore whether official Account Center WebView can safely expose UID/nickname/role list.
- Persist only non-sensitive identifiers if allowed.

Out of scope:

- Game login auth ticket.
- Automatic account switching.
- Persisting account token, role token, Cookie, device secret, private signatures.

### Low priority candidates only

- Battle record / daily note / SelfQuery: wait for Account Center role/UID research and official API evidence.
- Repair/predownload: wait for Hypergryph file manifest and staged package contract evidence.
- Global/Bilibili/Endfield support: require independent provider contracts.

## Capability Gate Recommendations

- Add explicit provider-level capability objects before enabling more Hypergryph features.
- Avoid page-local ad hoc `GameBiz.arknights_cn` checks when the capability belongs to a provider/domain.
- Keep `GameFeatureConfig` as visible page/feature gate, but source its future Hypergryph booleans from verified provider contracts where possible.
- Any code path receiving `CurrentGameId == null` must not silently call HoYoPlay services for Arknights.

## User-visible Status / Copy Strategy

Use one consistent UX state per capability instead of mixing hidden buttons, empty pages, and generic HoYo errors.

| Capability state | UX behavior | Copy strategy | Examples |
| --- | --- | --- | --- |
| Supported and verified | Show normal entry and execute normally. | No extra warning beyond existing feature copy. | `arknights_cn` launcher/install/package view/gacha records. |
| Basic support with known limitation | Show entry, but describe limitations near the action or in settings/help text. | “当前支持基础管理；游戏内目录/高级设置需验证后启用。” | Future screenshot page: Starward screenshots + external folders, no auto in-game screenshot dir. |
| Public official contract exists, not implemented yet | Hide by default in release UI or show neutral disabled state if a placeholder already exists. | “暂未支持，已确认官方公开接口，后续适配。” | Hypergryph launcher banner/news/announcement feed before P1 implementation. |
| No official/local contract yet | Keep hidden or disabled; do not show actionable controls. | “暂未支持，需确认官方接口或本地配置后启用。” | Arknights daily note, battle record, SelfQuery, predownload. |
| High-risk or intentionally out of scope | Hide UI and document as unsupported. | Avoid suggesting workarounds; say “不支持此能力”。 | Game login auth ticket, account switcher, private token/device-secret flows. |
| Unsupported channel / future placeholder | Show selector entry only if current product flow already exposes it; keep feature actions disabled. | “当前渠道的安装更新暂未支持，可配置自定义启动程序。” | `arknights_global`, `arknights_bilibili`, `endfield_*`. |
| Provider mismatch / null provider identity | Fail closed and log provider mismatch; do not fall back to HoYoPlay. | User-facing message should name the unsupported platform capability, not a HoYo API failure. | `CurrentGameId == null` for Arknights launcher content. |

Copy guidelines:

- Avoid “米游社 / HoYoLAB / HoYoPlay” wording in Hypergryph-specific user-facing errors unless explaining non-support in a developer/debug context.
- Avoid exposing sensitive terms like `x-account-token`, `role token`, `Cookie`, or `device_fp` in normal user copy; reserve them for explicit manual credential dialogs or developer docs.
- For unverified read/write settings, prefer read-only or hidden state over warning-heavy write UI.
- For public-feed features, prefer “打开外部链接” semantics over embedded WebView until the page contract is proven.
