# 森空岛接口研究

Date: 2026-05-26
Updated: 2026-05-26

## Summary

森空岛可以作为公开 Web 页面入口接入，但不建议把 `zonai.skland.com` 的内容流/公告 API 作为 Starward 后端直接接入。

可安全使用的形态：

- `https://www.skland.com/game/arknights`：明日方舟官方社区页面，普通浏览器/WebView 可打开。
- `https://www.skland.com/article?id=<id>` / `https://www.skland.com/post?id=<id>`：普通 Web shell 可打开，由前端继续加载详情。
- `https://zonai.skland.com/web/v1/game`：匿名 GET 可返回游戏与版区配置，包括 `gameId=1` 的明日方舟版区、快捷入口和部分 PC 链接。
- `https://zonai.skland.com/web/v1/game` 同时返回 `gameId=3` 的 `明日方舟：终末地` 版区配置，可作为未来社区/Web 入口候选证据。

不建议直接接入的形态：

- `https://zonai.skland.com/web/v1/bulletins/list?...`
- `https://zonai.skland.com/web/v1/rec/index?...`
- `https://zonai.skland.com/web/v1/feed/index?...`
- `https://zonai.skland.com/api/v1/game/player/...`
- `https://web-api.skland.com/account/info/hg`

这些接口要么需要登录态，要么需要前端签名上下文，不属于稳定公开 API contract。

## Verified Web Entry

`https://www.skland.com/` 返回公开 Web shell，静态资源主要来自：

- `https://bbs.hycdn.cn/skland-fe-static/skland-bbs/main.aea7cf76.js`
- `https://bbs.hycdn.cn/skland-fe-static/skland-bbs/3291.47b06a2f.js`

`https://www.skland.com/game/arknights` 返回 `200 OK`，页面标题为“明日方舟官方社区 - 森空岛”。

## Verified Anonymous Endpoints

### Game/Cate Config

```text
GET https://zonai.skland.com/web/v1/game
```

Result: `200 OK`.

Useful fields for `gameId=1`:

- `game.name`: `明日方舟`
- `cates`: `推荐(id=14)`, `官方(id=1)`, `论坛(id=2)`, `攻略(id=4)` 等版区
- `quickaccesses`: 签到福利、工具箱、历程报告、WIKI、干员图鉴、公招索引等入口
- `tag.id`: `474`

This endpoint is configuration-like and can be read anonymously, but it is still a Web frontend backing endpoint rather than a documented public API.

### Sticker Config

```text
GET https://zonai.skland.com/h5/v1/sticker-categories
```

Result observed from browser load: `200 OK`.

Not relevant to Starward launcher announcements.

## Signed Web API Behavior

Direct anonymous probes:

```text
GET https://zonai.skland.com/web/v1/bulletins/list?gameId=1&cateId=14
GET https://zonai.skland.com/web/v1/rec/index?pageSize=5&gameId=1
GET https://zonai.skland.com/web/v1/feed/index?pageSize=5&gameId=1
```

Initial raw calls returned `401` / `{"code":10000,"message":"请求异常"}`.

When loaded through the official Web app, the frontend first calls:

```text
GET https://zonai.skland.com/web/v1/auth/refresh
```

The successful API requests then include headers:

- `timestamp`
- `sign`
- `did`
- `platform: 3`
- `vname: 1.0.0`

The response from `/web/v1/auth/refresh` includes a temporary token:

```json
{"code":0,"message":"OK","data":{"token":"..."}}
```

The frontend bundle shows request signing logic that combines path/query/body, timestamp, selected headers, and token/secret. It also loads a device-ID SDK from:

```text
https://bbs.hycdn.cn/public/skland/others/skland-bbs/60e9c30fb0b1d1ca574c4522ca06fc7b.js
```

Therefore, reimplementing this in Starward would mean emulating the Web client signing/device flow. That is outside this task's privacy and stability boundary.

## Login-Required Account/Game APIs

The following direct probes returned login-required responses:

```text
GET https://zonai.skland.com/api/v1/game/player/binding
GET https://zonai.skland.com/api/v1/game/player/info?uid=1
GET https://zonai.skland.com/api/v1/game/attendance?gameId=1&uid=1
GET https://web-api.skland.com/account/info/hg
```

Observed responses:

- `zonai.skland.com/api/v1/game/...`: `401`, `{"code":10002,"message":"用户未登录"}`
- `web-api.skland.com/account/info/hg`: `401`, `{"message":"Unauthorized","statusCode":401}`

These are candidates only for a future explicit account-auth feature, not for a public announcement entry.

## 2026-05-26 Recheck

浮浮酱复验了当前公开状态：

```text
HEAD https://www.skland.com/game/arknights
```

Result: `200 OK`, `text/html`.

```text
GET https://zonai.skland.com/web/v1/game
```

Result: `200 OK`, `application/json`.

The anonymous game config currently includes:

| gameId | name | useful public meaning |
| --- | --- | --- |
| 1 | 明日方舟 | 森空岛明日方舟社区/版区配置 |
| 2 | 来自星尘 | 森空岛来自星尘社区/版区配置 |
| 3 | 明日方舟：终末地 | 森空岛终末地社区/版区配置 |
| 4 | 泡姆泡姆 | 森空岛泡姆泡姆社区/版区配置 |
| 100 | 纳斯特港 | 综合讨论区 |
| 101 | 开拓芯 | 单机/独立游戏讨论区 |

`gameId=3` returned cates such as `推荐(id=16)`, `论坛(id=11)`, `官方(id=12)`, `攻略(id=36)`, `互助(id=37)`, and quick accesses such as `每日签到`, `协议终端`, `配队工具`, `地图工具`, `WIKI`, `养成建议`, `支付中心`.

The signed/content/account probes still do not qualify as public backend contracts:

```text
GET https://zonai.skland.com/web/v1/bulletins/list?gameId=1&cateId=14
GET https://zonai.skland.com/web/v1/rec/index?pageSize=5&gameId=1
GET https://zonai.skland.com/web/v1/feed/index?pageSize=5&gameId=1
```

All returned `401` with `{"code":10000,"message":"请求异常"}` when called anonymously without the official frontend signing headers.

```text
GET https://zonai.skland.com/web/v1/auth/refresh
```

Returned `200 OK` with a temporary token, but useful content requests still require the frontend signing context (`timestamp`, `sign`, `did`, `platform`, `vname`). Starward should not emulate this signing/device flow for launcher/community content.

```text
GET https://zonai.skland.com/api/v1/game/player/binding
GET https://zonai.skland.com/api/v1/game/player/info?uid=1
GET https://zonai.skland.com/api/v1/game/attendance?gameId=1&uid=1
GET https://web-api.skland.com/account/info/hg
```

Returned login-required responses (`code=10002 用户未登录` or `401 Unauthorized`).

Conclusion: 森空岛当前可作为公开 Web/community entry 和匿名 game/cate 配置来源；不能作为 Starward 后端公告 feed、战绩、签到、便笺、账号或内容流 API 直接接入依据。

## 2026-05-26 Follow-up Recheck

再次复验当前可公开访问的边界：

```text
GET https://zonai.skland.com/web/v1/game
```

仍返回 `200 OK` / `application/json`，响应体包含 `gameId=1` 明日方舟和 `gameId=3` 明日方舟：终末地的社区配置、版区、图标、背景和 quick access 信息。该接口可以作为公开 Web/community entry 的配置证据，但不是 Starward 后端 feed、账号、签到、战绩、便笺、包体或 launcher provider contract。

匿名直连以下内容流接口仍未形成公开后端契约：

```text
GET https://zonai.skland.com/web/v1/bulletins/list?gameId=1&cateId=14
GET https://zonai.skland.com/web/v1/rec/index?pageSize=5&gameId=1
GET https://zonai.skland.com/web/v1/feed/index?pageSize=5&gameId=1
GET https://zonai.skland.com/web/v1/bulletins/list?gameId=3&cateId=14
GET https://zonai.skland.com/web/v1/rec/index?pageSize=5&gameId=3
GET https://zonai.skland.com/web/v1/feed/index?pageSize=5&gameId=3
```

这些接口匿名直连仍会失败或依赖官方前端签名上下文。即使 `/web/v1/auth/refresh` 可获取临时 token，内容请求仍需要 `timestamp`、`sign`、`did`、`platform`、`vname` 等前端签名/设备上下文。Starward 不应模拟该签名与设备流来接入森空岛内容流。

## 2026-05-26 Final Recheck

再次复验公开页面和匿名接口：

```text
HEAD https://www.skland.com/game/arknights
HEAD https://www.skland.com/game/endfield
```

均返回 `200 OK` / `text/html`，仍可作为外部浏览器社区入口。

```text
GET https://zonai.skland.com/web/v1/game
```

返回 `200 OK` / `application/json`，匿名响应仍包含 `gameId=1` 明日方舟和 `gameId=3` 明日方舟：终末地的社区配置。该接口仅能支持公开社区入口/配置证据，不能证明 launcher feed、包体、账号、签到、战绩、便笺或 SelfQuery 能力。

匿名直连内容接口仍返回签名异常：

```text
GET https://zonai.skland.com/web/v1/bulletins/list?gameId=1&cateId=14
GET https://zonai.skland.com/web/v1/rec/index?pageSize=5&gameId=1
GET https://zonai.skland.com/web/v1/feed/index?pageSize=5&gameId=1
GET https://zonai.skland.com/web/v1/bulletins/list?gameId=3&cateId=12
GET https://zonai.skland.com/web/v1/rec/index?pageSize=5&gameId=3
GET https://zonai.skland.com/web/v1/feed/index?pageSize=5&gameId=3
```

结果均为 `401` / `{"code":10000,"message":"请求异常"}`。

```text
GET https://zonai.skland.com/web/v1/auth/refresh
```

返回 `200 OK` 并包含临时 token，但内容接口仍需要官方前端签名/设备上下文，不能据此在 Starward 中复刻签名流。

```text
GET https://zonai.skland.com/api/v1/game/player/binding
GET https://web-api.skland.com/account/info/hg
```

分别返回 `401` 登录态错误。森空岛账号、玩家、签到、内容流类 API 仍不属于本任务可直接接入的公开 API。

## Implication For Current Task

For the current announcement entry button, the safest implementation remains a Starward-owned WebView that opens a public HTTP(S) page and does not emulate森空岛/鹰角 account, bridge, device, token, or request signing behavior.

Recommended URL choices:

1. Keep current PRD/design choice: `https://ak-webview.hypergryph.com/gameBulletin` for the captured public in-game announcement WebView.
2. If the product goal changes from “游戏内公告” to “森空岛社区”, use `https://www.skland.com/game/arknights` as a public Web/community entry.

Do not directly call signed森空岛 `web/v1` content APIs from Starward for this task.

## 2026-05-26 Current-State Recheck

再次用普通匿名 `GET` 请求复验当前可接入边界：

```text
GET https://www.skland.com/game/arknights
GET https://www.skland.com/game/endfield
```

均返回 `200 OK` / `text/html`，仍可作为外部浏览器公开社区入口。

```text
GET https://zonai.skland.com/web/v1/game
```

返回 `200 OK` / `application/json`，匿名响应仍包含 `gameId=1` 明日方舟和 `gameId=3` 明日方舟：终末地的社区配置。该接口只能作为公开社区入口/配置证据，不能证明 Starward 后端 feed、公告列表、包体、账号、签到、战绩、便笺或 SelfQuery 能力。

匿名直连内容流接口仍不是公开后端 contract：

```text
GET https://zonai.skland.com/web/v1/bulletins/list?gameId=1&cateId=1
GET https://zonai.skland.com/web/v1/bulletins/list?gameId=3&cateId=12
GET https://zonai.skland.com/web/v1/rec/index?pageSize=5&gameId=1
GET https://zonai.skland.com/web/v1/feed/index?pageSize=5&gameId=1
```

上述请求均返回 `401` / `{"code":10000,"message":"请求异常"}`。

```text
GET https://zonai.skland.com/web/v1/auth/refresh
```

仍返回 `200 OK` 和临时 token，但内容流接口仍要求官方前端签名/设备上下文，例如 `timestamp`、`sign`、`did`、`platform`、`vname`。Starward 不应保存、打印或复刻该 token/sign/device 流。

```text
GET https://zonai.skland.com/api/v1/game/player/binding
GET https://web-api.skland.com/account/info/hg
```

分别返回 `401` 登录态错误。结论不变：当前只接入公开 Web/community navigation；不直接接入森空岛后端内容流、账号、签到、战绩、便笺、SelfQuery 或包体能力。
