# Hypergryph / Arknights 独立公告窗口 Contract 研究

## 结论

**No-Go：暂不实现独立 Hypergryph / Arknights 公告窗口。**

本次低频公开研究没有证明 Hypergryph 存在可供 Starward 内部窗口直接打开的、来自官方 launcher contract 的稳定公告首页 / 公告中心 URL：

- `batch_proxy get_url_config` 当前只返回充值相关 `payment_url`，没有公告首页、公告中心、新闻中心或 notice-center 字段。
- `batch_proxy get_announcement` 当前返回的是分 tab 的公告/新闻条目列表，每条只有单条文章 `jump_url`；这满足 P1 launcher feed 外部打开语义，但不满足“独立公告窗口首页/中心 URL”门槛。
- 官方 launcher web JS 证据显示，首页聚合请求确实包含 `get_url_config` / `get_announcement`，但 `get_url_config_rsp.payment_url` 只被写入充值中心状态；公告列表把 `tabs[].announcements[].jump_url` 作为单条内容点击目标，并通过 native `openUrl` 打开，没有发现公告首页/中心 URL contract。
- `https://ak.hypergryph.com/news` 是公开可访问的官网情报中心页面，但本次没有在 `get_url_config`、`get_announcement` 或官方 launcher web JS evidence 中发现它作为 launcher 公告首页/中心 contract 被引用；按本任务约束，不能用普通官网新闻页替代 launcher contract。
- 单条 `https://ak.hypergryph.com/news/{id}` 页面公开可访问、无需账号态/bridge/JS 注入即可返回 HTML，但它是单条公告，不是全局公告首页/中心，不能作为右侧入口或窗口主页。

因此 Research Gate C 不满足。Starward 应继续保留已完成的 P1 行为：在 launcher feed 中展示 Hypergryph banner / announcement 列表，并通过系统外部浏览器打开官方 `jump_url`；不新增窗口、不复用 HoYo `GameNoticeWindow` / `GameNoticeClient` / `InGameNoticesWindow`。

## 研究边界与安全约束

执行请求均为公开 `http/https` 请求：

- 未发送账号 token。
- 未发送 Cookie。
- 未发送 device secret。
- 未发送真实 device id。
- 未发送私有签名。
- 未模拟 `HGJsBridge` / native bridge。
- 未注入 JavaScript。
- 未高频抓取。

备注：`launcher.hypergryph.com` 的响应头包含服务端下发的 `Set-Cookie: aliyungf_tc=...`，研究请求没有携带 Cookie，也没有保存或复用该 Cookie。

## 已阅读的项目证据

- `src/Starward.Core/Hypergryph/HypergryphClient.cs`
  - 当前 P1 已类型化 `get_banner` / `get_announcement` 的 `batch_proxy` 请求。
  - 请求参数使用 Arknights CN appcode `GzD1CpaWgmSq1wew`、`channel: "1"`、`sub_channel: "1"`、`language: "zh-cn"`、`platform: "Windows"`、`source: "launcher"`。
- `src/Starward.Core/Hypergryph/HypergryphLauncherContent.cs`
  - 当前模型仅覆盖 banner 与 announcement feed；没有 URL config / 公告中心主页模型。
- `src/Starward/Features/GameLauncher/HypergryphLauncherContentService.cs`
  - 只负责把 Hypergryph launcher feed 转为 `GameBanner` / `GamePostGroup`，并只允许公开 `http/https` URL。
- `.pi/project/tasks/archive/2026-05/05-20-arknights-hypergryph-launcher-feed/prd.md`
  - P1 任务明确范围是 launcher feed + 外部浏览器打开。
  - 历史研究记录指出 `batch_proxy` 可请求 `get_main_bg_image`、`get_banner`、`get_announcement`、`get_url_config`。
  - 历史结论已确认不实现独立 Hypergryph 游戏内公告窗口。
- `.pi/project/tasks/archive/2026-05/05-07-hypergryph-arknights-download/research/hypergryph-launcher-assets-api.md`
  - 历史研究从官方 launcher web 包确认 `index.b79717.js` 使用 `https://launcher.hypergryph.com/api/proxy/web/batch_proxy`。
  - 官方 web UI 的 batch request kinds 包含 `get_announcement` 和 `get_url_config`。
  - 官方 web UI 通过 Qt WebChannel / `HGJsBridge` / `SendMsgToNative("openUrl", ...)` 打开 banner 与 announcement 的 `jump_url`。
  - 该历史证据没有记录公告首页 / 公告中心 URL。
- `src/Starward/Features/GameFeatureConfig.cs`
  - `arknights_cn` 未启用 `InGameNoticesWindow`。
- `src/Starward/Features/GameLauncher/GameBannerAndPost.xaml.cs`
  - `CurrentGameId is null` 时 `Button_InGameNotices` 直接折叠；`arknights_cn` 没有 HoYoPlay `GameId`，不会进入 HoYo 公告 URL / 红点路径。

## 公开请求 A：`get_url_config` + `get_announcement`

### Endpoint

```text
POST https://launcher.hypergryph.com/api/proxy/web/batch_proxy
Content-Type: application/json
```

### Payload

```json
{
  "proxy_reqs": [
    {
      "kind": "get_url_config",
      "get_url_config_req": {
        "appcode": "GzD1CpaWgmSq1wew",
        "language": "zh-cn",
        "channel": "1",
        "sub_channel": "1",
        "platform": "Windows",
        "source": "launcher"
      }
    },
    {
      "kind": "get_announcement",
      "get_announcement_req": {
        "appcode": "GzD1CpaWgmSq1wew",
        "language": "zh-cn",
        "channel": "1",
        "sub_channel": "1",
        "platform": "Windows",
        "source": "launcher"
      }
    }
  ]
}
```

### Result

- HTTP status: `200`。
- Top-level response field: `proxy_rsps`。
- `get_url_config_rsp` fields:

```json
{
  "payment_url": "https://user.hypergryph.com/payment/arknights/?source_from=launcher"
}
```

- `get_announcement_rsp` fields:
  - `data_version`: empty string in this observation。
  - `tabs`: 2 groups。
  - First tab:
    - `tabName`: `公告`
    - `tab_id`: `30`
    - announcements: 4。
  - Second tab:
    - `tabName`: `新闻`
    - `tab_id`: `31`
    - announcements: 1。
  - Announcement item fields observed:
    - `content`
    - `jump_url`
    - `start_ts`
    - `id`
    - `need_token`
    - `pin`
  - All 5 observed `jump_url` hosts: `ak.hypergryph.com`。
  - All 5 observed `need_token`: `true`。

Representative observed items:

```text
公告 / id=172 / need_token=true / jump_url=https://ak.hypergryph.com/news/3044 / content=SideStory「众生行记」复刻即将开启
公告 / id=162 / need_token=true / jump_url=https://ak.hypergryph.com/news/3046 / content=《明日方舟》七周年庆典即将开启
新闻 / id=173 / need_token=true / jump_url=https://ak.hypergryph.com/news/2823 / content=制作组通讯#65期
```

### Interpretation

`get_url_config` 没有返回公告中心或公告首页 URL。`get_announcement` 返回的是可展示 feed 数据与单条文章 `jump_url`，不是稳定公告首页/中心。即使条目按 tab 分组，也不能把“第一条公告”或“当前 tab 第一条”包装成独立公告窗口主页。

## 官方 launcher web JS 证据 D：URL 使用方式

### Source

```text
D:/Hypergryph Launcher/1.3.1/res/web/index.b79717.js
.pi/project/tasks/archive/2026-05/05-07-hypergryph-arknights-download/research/hypergryph-launcher-assets-api.md
```

### Observed snippets / behavior

- 首页聚合请求构造函数包含：

```text
proxy_reqs: [
  { kind: "get_sidebar", ... },
  { kind: "get_single_ent", ... },
  { kind: "get_main_bg_image", ... },
  { kind: "get_banner", ... },
  { kind: "get_announcement", ... },
  { kind: "get_url_config", ... }
]
```

- `get_url_config_rsp` 在官方 web UI 中只观察到用于充值中心：

```text
a({ topupCenterUrl: v?.payment_url || "" })
```

- 公告列表把 `get_announcement_rsp.tabs` 映射为 tab + item 列表，item URL 来自单条 `jump_url`：

```text
content: e.announcements.map(e => ({
  url: e.jump_url,
  title: e.content,
  date: ...,
  need_token: e.need_token
}))
```

- banner / announcement 点击都通过官方 native bridge 的 `openUrl` 语义打开对应 `jump_url`：

```text
SendMsgToNative("openUrl", { type, url, isNeedToken })
launcher_notice_jump_event ... { appcode, jump_url, tab_id }
launcher_banner_jump_event ... { appcode, jump_url, id }
```

### Interpretation

官方 launcher web JS 证据进一步支持 P1 的设计：banner / announcement 是 launcher 首页 feed，点击目标是单条 `jump_url`，由官方 native `openUrl` 交给外部/原生层处理。当前没有发现官方 web UI 使用 `get_url_config` 或其他字段作为公告首页 / 公告中心入口，也没有发现 `https://ak.hypergryph.com/news` 作为 launcher announcement home contract 被引用。

该证据不能作为 Go 条件；它反而说明不应在 Starward 中模拟 `HGJsBridge`、不应 JS 注入、也不应把单条 `jump_url` 包装成独立窗口主页。

## 公开页面测试 B：单条公告页

### URL

```text
https://ak.hypergryph.com/news/3044
```

### Result

- HTTP status: `200`。
- Final URL: `https://ak.hypergryph.com/news/3044`。
- Content-Type: `text/html; charset=utf-8`。
- HTML title: `[活动预告]SideStory「众生行记」复刻即将开启 - 明日方舟`。
- 在已读取 HTML 片段内未发现 `HGJsBridge` / `hgjsbridge` / `nativeBridge` / `openUrl` 字符串。
- 未携带账号态、Cookie、device secret、真实 device id 或私有签名即可访问。

### Interpretation

单条公告页公开可访问，说明 P1 feed 的外部浏览器打开语义有效。但该页面不是公告首页/中心，不满足独立窗口入口要求。

## 公开页面测试 C：官网情报中心页

### URL

```text
https://ak.hypergryph.com/news
```

### Result

- HTTP status: `200`。
- Final URL: `https://ak.hypergryph.com/news`。
- Content-Type: `text/html; charset=utf-8`。
- HTML title: `情报中心 - 明日方舟`。
- 在已读取 HTML 片段内未发现 `HGJsBridge` / `hgjsbridge` / `nativeBridge` / `openUrl` 字符串。
- 未携带账号态、Cookie、device secret、真实 device id 或私有签名即可访问。

### Interpretation

该页面看起来像公开官网新闻/情报中心，技术上可被普通浏览器读取。但本任务 Research Gate C 要求 URL 必须来自官方 launcher contract，例如 `get_url_config`、`get_announcement` 或官方 launcher web JS 使用方式。本次 `get_url_config` 未返回它，`get_announcement` 也只返回单条 `/news/{id}` URL。因此该 URL 不能作为 Starward 独立公告窗口 contract。

## 候选 URL 评估

| Candidate | Source | Is home / center? | Public access | Needs account token/Cookie/device secret/signature? | Needs bridge / JS injection? | Gate result |
| --- | --- | --- | --- | --- | --- | --- |
| `https://user.hypergryph.com/payment/arknights/?source_from=launcher` | `get_url_config_rsp.payment_url` | No, payment page | Not tested further; unrelated | Not relevant | Not relevant | Reject: not announcement URL |
| `https://ak.hypergryph.com/news/3044` and other `/news/{id}` | `get_announcement_rsp.tabs[].announcements[].jump_url` | No, single article | HTTP 200 for representative item | No credential sent; page loaded publicly | No bridge / injection observed in fetched HTML | Reject: single item only |
| `https://ak.hypergryph.com/news` | Public website probe, not returned by launcher contract | Yes, appears to be 情报中心 | HTTP 200 | No credential sent; page loaded publicly | No bridge / injection observed in fetched HTML | Reject: not proven as launcher contract |

## Research Gate C Checklist

| Gate | Result | Evidence |
| --- | --- | --- |
| Stable official announcement home/center URL exists | Fail | `get_url_config` only returned `payment_url`; `get_announcement` only returned single article URLs; official launcher web JS uses announcement `jump_url` through `openUrl`, not a home/center URL. |
| URL comes from official launcher contract | Fail | No launcher-contract home/center URL found in `get_url_config`, `get_announcement`, or official launcher web JS usage. |
| URL is public `http/https` | Partial | Single item URLs and public website news page are public `https`, but no valid home/center contract URL exists. |
| No account token/Cookie/device secret/real device id/private signature | Pass for research requests | No such values were sent. Response `Set-Cookie` was not used. |
| No native bridge / HGJsBridge simulation | Pass for research requests | No bridge simulated. |
| No JS injection needed to read main content | Pass for tested public pages only | Single article and public news page returned ordinary HTML; however they do not satisfy source contract. |
| WebView2 can directly load main content | Not proven / not needed | Gate already fails before implementation threshold; no WebView2 product test performed. |
| Clear official allowed hosts/pattern | Fail | `ak.hypergryph.com/news/{id}` is only item pattern, not window home/center contract. |
| Safe fallback to browser for same official home URL | Fail | No valid same official home URL from launcher contract. |

## Product Decision

- 不写产品代码。
- 不新增 `HypergryphAnnouncementService`。
- 不新增 `HypergryphAnnouncementWindow`。
- 不把 `https://ak.hypergryph.com/news` 硬编码为公告窗口主页。
- 不把第一条 announcement `jump_url` 作为窗口主页。
- 不修改 `GameFeatureConfig.arknights_cn`，继续不启用 `InGameNoticesWindow`。
- 保持 P1 launcher feed + 系统外部浏览器打开 `jump_url` 的行为。
- `arknights_cn` 继续不进入 HoYo `GameNoticeWindow` / `GameNoticeClient.GetGameNoticeUrl` / `GameNoticeClient.IsNoticeAlertAsync` 路径。

## 后续建议

只有未来官方 launcher contract 明确返回类似 `announcement_home_url` / `news_center_url` / `notice_center_url`，或官方 launcher web JS 可证明稳定使用某个全局公告中心 URL 时，才重新评估 Go。重新评估时仍需遵守：公开 URL、无账号态、无 device secret、无 bridge 模拟、无 JS 注入、明确 allowed host/pattern、WebView 加载失败可安全 fallback 到同一官方主页 URL。
