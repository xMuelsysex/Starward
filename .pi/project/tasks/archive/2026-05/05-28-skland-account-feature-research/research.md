# 森空岛鹰角账号功能研究报告

## Date

2026-05-28

## HoYo Baseline

Starward 现有 HoYo 账号态能力依赖 Hyperion / HoYoLAB / HoYo account contract：

- `GameRecordPage` / `GameRecordService`：读取 HoYo 角色绑定、战绩索引、深渊/战场/模拟宇宙等玩法数据。
- `DailyNoteButton` / `DailyNote`：读取 HoYo 实时便笺/体力类数据。
- `SelfQueryPage`：HoYo-specific 查询路径。
- `GameAuthLoginButton` / account switcher：HoYo/米哈游登录授权与本地账号切换边界。
- HoYo gacha：HoYo game-local authkey/WebCache 或 HoYo 账号 fallback；与 Arknights Account Center gacha 是不同 contract。

这些路径使用 HoYo GameBiz/GameId、HoYo cookie/UID/client API，不可直接复用到森空岛/鹰角。

## Endpoint Probe Matrix

Research used anonymous public requests only. No real login token, Cookie, authorization header, `did`, `sign`, device secret, or player data was sent or persisted.

| Candidate | Endpoint | Result | Contract Meaning |
| --- | --- | --- | --- |
| Public community page | `GET https://www.skland.com/game/arknights` / `endfield` | `200 text/html` | Public Web navigation only. No account contract. |
| Anonymous game config | `GET https://zonai.skland.com/web/v1/game` | `200`, `code=0`, game/cate/quick-access list | Public display/config metadata only. Does not prove account/feed/daily-note. |
| Bulletin/feed/recommendation | `GET https://zonai.skland.com/web/v1/bulletins/list?...`, `/web/v1/rec/index?...`, `/web/v1/feed/index?...` | `401`, `code=10000`, `message=请求异常` for Arknights and Endfield samples | Requires official frontend signing/device context. No backend feed Go. |
| Frontend temporary token | `GET https://zonai.skland.com/web/v1/auth/refresh` | `200`, `code=0`, returns `data.token` | Part of signed frontend flow. Token was intentionally not persisted in this report. Starward must not replay/emulate it. |
| Player binding | `GET https://zonai.skland.com/api/v1/game/player/binding` | `401`, `code=10002`, `message=用户未登录` | Login-required role binding. Not public. |
| Player info / battle record candidate | `GET https://zonai.skland.com/api/v1/game/player/info?uid=0` | `401`, `code=10002`, `message=用户未登录` | Login-required player/account data. Dummy uid only; no player data fetched. |
| Attendance / sign-in candidate | `GET https://zonai.skland.com/api/v1/game/attendance?gameId=1&uid=0` | `401`, `code=10002`, `message=用户未登录` | Login-required attendance data/action. Dummy uid only; no player data fetched. |
| Account info | `GET https://web-api.skland.com/account/info/hg` | `401`, `{"message":"Unauthorized","statusCode":401}` | Account-auth API, not public. |

## Candidate Mapping

| HoYo capability | Skland / Hypergryph candidate | Channel scope | Decision |
| --- | --- | --- | --- |
| Battle record / role list | `api/v1/game/player/binding`, `api/v1/game/player/info` | CN Skland only; Bilibili/global not proven | **No-Go** without explicit Skland auth/security design and official account contract. |
| Daily note / stamina | No anonymous public equivalent found; possible player endpoint family would be login-required | CN Skland only; Bilibili/global not proven | **No-Go**. |
| Attendance / sign-in | `api/v1/game/attendance` | CN Skland only; Bilibili/global not proven | **No-Go**; login-required and may mutate account/sign-in state. |
| Community feed / bulletin / recommendation | `web/v1/bulletins/list`, `web/v1/rec/index`, `web/v1/feed/index` | Arknights and Endfield CN Skland samples | **No-Go as backend service**; signed frontend content. Public page navigation remains Limited-Go. |
| Public community page | `https://www.skland.com/game/arknights`, `https://www.skland.com/game/endfield` | CN/Bilibili entries using Chinese Skland public page; global not proven | **Limited-Go** for external navigation only. |
| SelfQuery-like account query | No public Skland SelfQuery contract found | None | **No-Go**. |
| Account info / account switch | `web-api.skland.com/account/info/hg` and login flow | CN Skland account only; Bilibili/global not proven | **No-Go** in this task; would require new auth design, token storage/redaction/logout/failure behavior. |
| Gacha sync | Arknights Account Center gacha flow already separate | `arknights_cn` only in existing gacha task | Out of scope; do not treat Account Center gacha token as Skland account token. |

## Auth / Signing / Device Boundary

Observed and previously documented Skland Web content requests depend on frontend-managed fields:

- `timestamp`
- `sign`
- `did`
- `platform`
- `vname`
- temporary token from `/web/v1/auth/refresh`

Starward must not copy, hardcode, derive, or replay private signing/device behavior. A backend service that periodically calls these endpoints would risk persisting or logging `token`, `Cookie`, authorization headers, device identifiers, signatures, and player data. That is materially different from opening a public Web page.

## Privacy Risk

- Role binding/player info can reveal UID, server/channel, nickname, progression, roster/record data, and game activity.
- Daily-note/stamina and attendance reveal near-real-time play cadence and may trigger account actions.
- Account info may reveal Hypergryph account identity and login state.
- Feed signing fields may expose device/browser fingerprint and temporary frontend token.
- Any future authenticated feature must include explicit consent, secure storage, redaction, logout/revoke, and failure behavior before implementation.

## CN / Bilibili / Global / Endfield Distinction

- CN/Bilibili Arknights can share public Skland community page navigation only where already specified.
- CN Skland account endpoints do not prove Bilibili account binding behavior.
- CN Skland account endpoints do not prove global Gryphline behavior.
- Endfield appearing in `web/v1/game` and having a public Skland page proves community navigation only, not package/feed/account/daily-note.

## Final Decision

- Public Web navigation: **Limited-Go** for documented Skland pages only.
- Anonymous config: **Limited-Go** as display/config evidence only.
- Signed frontend content feed: **No-Go** as Starward backend integration.
- Account, player binding/info, battle record, daily-note, attendance, SelfQuery, account switching: **No-Go** for this task.
- Future authenticated Skland product: **Requires separate security design**; no implementation task is created here because no minimal safe account-state capability is proven beyond public navigation/config.
