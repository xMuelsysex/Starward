# 明日方舟公告入口按钮

## Goal

为明日方舟 launcher feed 补公告入口按钮/图标，点击后打开抓包确认的明日方舟游戏内公告 WebView；红点和未读提醒继续 No-Go。

## Confirmed Facts

- `GameBannerAndPost.xaml` 已有右侧公告按钮 `Button_InGameNotices`，图标为 `FontIcon Glyph="&#xE789;"`，布局位置与图 #2 中的右侧入口一致。
- `arknights_cn` 没有 HoYoPlay `GameId`，原 `CurrentGameId is null` 分支会隐藏公告入口。
- `OpenGameNoticeWindowCommand` 原本只支持 HoYo `GameNoticeWindow`，该窗口依赖 HoYo `GameNoticeClient.GetGameNoticeUrl(...)`、HoYo UID 和 `miHoYoGameJSSDK` 注入，不适合明日方舟。
- 公开 `batch_proxy get_url_config + get_announcement` 复查结果：`get_url_config_rsp` 仍只有 `payment_url`，没有官方 launcher 公告中心 URL；`get_announcement_rsp` 只有单条 `jump_url` feed。
- 2026-05-26 抓包确认游戏内公告页面使用 `https://ak-webview.hypergryph.com/gameBulletin`，标题为 `公告 | 明日方舟 - Arknights`。
- 该页面的普通公告列表和详情 API 可公开读取：`/api/game/bulletinList?target=Android` 与 `/api/game/bulletin/{cid}`；后续复查确认 `target=Windows` 也返回公开公告列表，适合 Starward PC 端入口。
- 页面 JS 会调用 native bridge 的 `close`、`openUrl`、`getToken` 等能力；普通 `displayType == 1` 公告不需要 token，调查/活动类跳转可能需要 token。
- 红点/未读提醒仍无官方 unread / alert contract，不纳入本任务。

## Requirements

- 明日方舟 launcher feed 有公告/新闻分组时，应显示右侧公告入口图标，使 UI 与已有 HoYo launcher feed 的入口位置保持一致。
- 入口不得显示红点，不得调用 HoYo `GameNoticeClient.IsNoticeAlertAsync` / `getAlertAnn`。
- 入口不得复用 HoYo `GameNoticeWindow`，不得注入 `miHoYoGameJSSDK`。
- 入口点击行为必须只使用公开 `http/https` URL，不发送账号 token、Cookie、真实 device id、device secret 或私有签名。
- 入口点击后打开 Starward 自己的内嵌 WebView 窗口，加载 `https://ak-webview.hypergryph.com/gameBulletin?target=Windows`。
- 内嵌窗口允许最小 Hypergryph WebView bridge：只处理页面关闭和公开外链打开。
- 内嵌窗口不得实现 `getToken` / `getPlayerToken` / 账号态能力；调查/活动类 token 跳转不伪装成游戏客户端可用能力。
- 内嵌窗口应限制顶层导航范围：公告 WebView 页面留在窗口内；其他 `http/https` URL 外部浏览器打开；非 `http/https` 阻止。
- WebView 初始化失败或页面加载失败时应记录非敏感日志并关闭/失败返回，不影响 launcher feed 展示。

## Acceptance Criteria

- [x] `arknights_cn` 有可展示公告/新闻 feed 时，Pivot 右侧显示公告入口图标。
- [x] `arknights_cn` 入口图标不显示红点。
- [x] 点击 `arknights_cn` 入口不会创建 HoYo `GameNoticeWindow`，不会调用 HoYo notice URL / alert API。
- [x] 点击 `arknights_cn` 入口打开独立 Starward WebView 窗口，加载 `https://ak-webview.hypergryph.com/gameBulletin?target=Windows`。
- [x] WebView 窗口不会注入 `miHoYoGameJSSDK`，不会读取/写入账号 token、Cookie、device id、device secret 或私有签名。
- [x] WebView 只桥接关闭和公开外链打开，不实现 token bridge。
- [x] 页面右上角 `X` 能关闭 Starward 的公告窗口。
- [x] WebView 导航限制符合要求：公告页面留在窗口内，其他公开链接外部打开，非公开 scheme 阻止。
- [x] WebView 初始化/加载失败不会影响 launcher feed 展示。
- [x] HoYoPlay 游戏现有公告入口、公告窗口和红点逻辑不回归。
- [x] `./build.ps1` 通过。

## Decision

- 用户选择方案 2：做 Starward 自己的内嵌 WebView 窗口。
- 最新抓包后，入口从官网情报中心改为游戏内公告 WebView：`https://ak-webview.hypergryph.com/gameBulletin`；Starward PC 端实际加载 `target=Windows` 公开列表。
- 不采用系统浏览器外部打开，因为它与当前 feed item 外部打开行为重合，入口价值不足。

## Notes

- 不做红点/未读提醒，避免缺少 contract 时因小失大。
- 不复用 HoYo `GameNoticeWindow`，不把明日方舟强行映射到 HoYoPlay 公告体系。
- 不实现账号 token、Cookie、设备标识、设备密钥或私有签名。
