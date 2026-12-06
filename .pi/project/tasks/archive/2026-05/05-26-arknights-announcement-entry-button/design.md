# 明日方舟公告入口按钮 - Design

## Boundary

本任务实现 Starward 自己的明日方舟游戏内公告 WebView 入口：

- 在 `GameBannerAndPost` 的右侧公告入口位置显示图标。
- 点击后打开一个新的 Starward WebView 窗口，加载 `https://ak-webview.hypergryph.com/gameBulletin?target=Windows`。
- 不实现红点、未读提醒、账号态公告、token bridge、Cookie、设备标识、设备密钥或私有签名。
- 只实现最小关闭/外链 bridge，让页面右上角 `X` 可以关闭 Starward 窗口，公告内外链可以交给系统浏览器。

## Architecture

### UI Entry

复用 `GameBannerAndPost.xaml` 里已有的 `Button_InGameNotices` 视觉位置和图标。

`UpdateGameNoticeAlertAsync()` 保持 HoYo 逻辑不变，但对 `CurrentGameId is null` 且 `HypergryphGameRegistry.HasCapability(CurrentGameBiz, AnnouncementWindow)` 的情况：

- 有公告/新闻 feed 时显示按钮。
- `IsGameNoticesAlert = false`。
- 不调用 `_gameNoticeService.IsNoticeAlertAsync(...)`。

### Window

新增 `ArknightsAnnouncementWindow`，放在 `src/Starward/Features/GameLauncher/`。

窗口模式参考 `GameNoticeWindow` 的外观与父窗口定位：

- 透明背景。
- 覆盖主窗口内容区域。
- Escape 关闭。
- WebView 临时 profile。
- 加载失败关闭并记录日志。

但不复用 `GameNoticeWindow`，因为该窗口包含 HoYo URL、HoYo UID 和 `miHoYoGameJSSDK` 注入。

### WebView Entry

固定入口 URL：

```text
https://ak-webview.hypergryph.com/gameBulletin?target=Windows
```

已确认的普通公告公开 API：

```text
https://ak-webview.hypergryph.com/api/game/bulletinList?target=Android
https://ak-webview.hypergryph.com/api/game/bulletinList?target=Windows
https://ak-webview.hypergryph.com/api/game/bulletin/{cid}
```

`ArknightsAnnouncementWindow` 接收当前 `GameBiz`，通过集中方法生成入口 URL。当前 CN 与 Bilibili 服共享公开 PC 公告窗口；不追加 `channel` / `sub_channel` query，因为当前官方页面脚本只读取 `target`，公开列表接口在 `target=Windows` 下带不带 Bilibili 参数返回相同内容，不能据此伪造渠道化公告能力。

页面资源来自：

```text
https://web.hycdn.cn/arknights/webview/...
https://web.hycdn.cn/announce/images/...
```

### Bridge Contract

页面的官方 JS 最终通过 `window.HGSDK.postMessage(...)` 调用 native bridge。

Starward 只处理：

- `close` -> `Close()` Starward 公告窗口。
- `openUrl` / `window.open` -> 公开 `http/https` 外链交给系统浏览器。

Starward 不处理：

- `getPlayerToken`
- `getToken`
- `getPlayerInfo`
- 任何账号态、Cookie、设备、签名能力

右上角关闭按钮当前调用 `SC.close()`，会走 `HGSDK.postMessage({ type: "close" })`。代码另有点击捕获兜底，仅用于关闭窗口。

### Navigation Contract

WebView 顶层内部允许：

- `https://ak-webview.hypergryph.com/`
- `https://ak-webview.hypergryph.com/gameBulletin`
- `https://ak-webview.hypergryph.com/api/game/bulletin...`
- `https://ak-webview.hypergryph.com/analytics/collect`
- `https://web.hycdn.cn/arknights/webview/...`
- `https://web.hycdn.cn/announce/images/...`

其他 `http` / `https` 导航：

- 取消 WebView 内部导航。
- 用系统浏览器打开。

非 `http` / `https`：

- 取消导航，不打开。

## Security / Privacy

- 不发送账号 token。
- 不发送 Cookie。
- 不发送真实 device id。
- 不发送 device secret。
- 不发送私有签名。
- 不实现 token bridge。
- 日志只记录非敏感 URL 主机/初始化错误。

## Compatibility

HoYoPlay 游戏保持现状：

- `GameNoticeWindow` 不改语义。
- `GameNoticeClient.GetGameNoticeUrl(...)` 不改。
- `IsNoticeAlertAsync(...)` 仍只在 HoYoPlay `CurrentGameId` 存在且 feature 支持公告窗口时调用。

明日方舟 feed item 点击仍保留现有 `Hyperlink NavigateUri` 行为；右侧入口提供的是内嵌公告窗口。

## Trade-Off

`https://ak-webview.hypergryph.com/gameBulletin` 来自 2026-05-26 游戏内公告抓包和公开页面验证，不来自 launcher `get_url_config`。Starward PC 端显式传入 `target=Windows`，但不传官方页面未读取的渠道参数。因此实现保持 Starward 自己的内嵌入口语义，并严格限制 bridge 到关闭/外链，不扩展到账号态或 unread/red-dot。
