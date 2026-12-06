# Arknights In-Game Announcement Capture

Date: 2026-05-26

## Capture Method

- Started `netsh trace` with packet capture enabled.
- Launched `D:/arknights_cn/Arknights.exe`.
- User opened the in-game announcement UI, then trace was stopped.
- Converted the ETL with `pktmon etl2txt`.
- No TLS decryption, certificate installation, process injection, hook, token reuse, Cookie reuse, device id, device secret, or private signature was used.

Capture directory:

```text
C:\Users\Muelsyse\AppData\Local\Temp\starward-arknights-announcement-capture-20260526-170052
```

## Observed Domains

Relevant DNS/trace observations included:

```text
launcher.hypergryph.com
game-config.hypergryph.com
ak-conf.hypergryph.com
as.hypergryph.com
ak-gs-gf.hypergryph.com
web.hycdn.cn
event-log-api-data-lake-prod-cn.hypergryph.com
event-log-api-ipv6.hypergryph.com
ak-webview.hypergryph.com
```

The key finding is:

```text
ak-webview.hypergryph.com
```

This domain appeared during the in-game announcement interaction and is more specific than the public official-site news center.

## Public WebView Entry

Unauthenticated request:

```text
curl.exe -I -L https://ak-webview.hypergryph.com/gameBulletin
```

Result:

```text
HTTP/1.1 200 OK
Content-Type: text/html; charset=utf-8
Server: TencentEdgeOne
Cache-Control: max-age=0
```

The root URL redirects to `/gameBulletin`:

```text
https://ak-webview.hypergryph.com/ -> 302 /gameBulletin
```

The HTML page title is:

```text
公告 | 明日方舟 - Arknights
```

Observed public assets:

```text
https://web.hycdn.cn/arknights/webview/analytics.ac8f87.js
https://web.hycdn.cn/arknights/webview/game_i18n.f2bc86.js
https://web.hycdn.cn/arknights/webview/react.632b36.js
https://web.hycdn.cn/arknights/webview/commons.d1601a.js
https://web.hycdn.cn/arknights/webview/game.d280cd.js
```

## Public Data API

The public WebView JS uses:

```text
GET /api/game/bulletinList?target=Android
GET /api/game/bulletin/{cid}
```

Unauthenticated request:

```text
curl.exe -L https://ak-webview.hypergryph.com/api/game/bulletinList?target=Android
```

Result:

```json
{
  "status": 0,
  "code": 0,
  "msg": "",
  "data": {
    "list": [
      {
        "cid": "3363",
        "title": "...",
        "category": 1,
        "displayTime": "2026-05-26",
        "updatedAt": 1779703626,
        "sticky": false
      }
    ],
    "popup": {
      "popupList": [],
      "defaultPopup": "3363"
    }
  }
}
```

`target=PC` and missing `target` returned an empty list in this observation. The official JS defaults to `Android` when the URL does not provide `target`.

Unauthenticated detail request:

```text
curl.exe -L https://ak-webview.hypergryph.com/api/game/bulletin/3363
```

Result fields:

```text
cid
displayType
title
category
header
content
jumpLink
bannerImageUrl
displayTime
updatedAt
```

The returned `content` is HTML and image URLs are public `https://web.hycdn.cn/announce/images/...`.

## Bridge / Token Boundary

The public JS contains bridge calls for:

```text
close
openUrl
getToken
toast
analytics/reporting
```

Observed behavior from JS:

- Standard text/image announcements (`displayType == 1`) load from the public JSON APIs and render without token.
- Links inside announcement HTML call the native `openUrl` bridge if clicked.
- Survey/event display types may call `getToken()` and append `token` or `game_role_token` to `jumpLink`.

Product boundary for Starward:

- It is reasonable to embed `https://ak-webview.hypergryph.com/gameBulletin` as a public in-game announcement WebView candidate.
- Do not implement `getToken`.
- Do not provide account token, Cookie, device id, device secret, or private signature.
- If the page requests token-only survey/event behavior, Starward should not emulate the game client token bridge.
- External links should be opened externally; non-public schemes should be blocked.

## Updated Assessment

This capture changes the earlier assessment:

- `https://ak.hypergryph.com/news` remains only the public official-site news center.
- `https://ak-webview.hypergryph.com/gameBulletin` is the better candidate for the Arknights in-game announcement-style window.
- The ordinary announcement list and detail API are publicly readable without token/Cookie.

Remaining caution:

- This is captured from live game behavior, not from the public launcher `get_url_config` contract.
- Red dot/unread remains out of scope; the page has local browser history-based `new` styling, not an official Starward unread contract.
