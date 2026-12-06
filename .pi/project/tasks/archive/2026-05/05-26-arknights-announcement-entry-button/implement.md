# 明日方舟公告入口按钮 - Implementation

## Checklist

1. 新增 `ArknightsAnnouncementWindow.xaml` / `.xaml.cs`。
   - 加载 `https://ak-webview.hypergryph.com/gameBulletin?target=Windows`。
   - 接收当前 `GameBiz`，通过集中方法生成入口 URL；当前 CN / Bilibili 服共享公开 PC 公告窗口，不追加官方页面未读取的渠道参数。
   - 复用主窗口覆盖式尺寸与 Escape 关闭模式。
   - WebView 初始化失败时记录日志并关闭。
   - `NavigationStarting` 限制允许路径，外部 `http/https` 用系统浏览器打开，非公开 scheme 阻止。
   - 注入最小 bridge：只处理 `close` 和公开外链，不实现 token。
2. 修改 `GameBannerAndPost.xaml.cs`。
   - `CurrentGameId is null && HypergryphGameRegistry.HasCapability(CurrentGameBiz, AnnouncementWindow) && HasPostGroups` 时显示 `Button_InGameNotices`。
   - 明日方舟入口不显示 `Image_GameNoticesAlert`。
   - `OpenGameNoticeWindow()` 对支持 Hypergryph 公告窗口能力的 GameBiz 打开 `ArknightsAnnouncementWindow(CurrentGameBiz)`，其他 HoYoPlay 游戏保持原 `GameNoticeWindow`。
3. 保持 HoYoPlay 公告窗口和红点逻辑不变。
4. 验证：
   - `rg` 检查明日方舟路径不调用 HoYo `GameNoticeClient.GetGameNoticeUrl` / `IsNoticeAlertAsync`。
   - `rg` 检查没有实现账号 token、Cookie、device secret 或私有签名。
   - `./build.ps1`。
   - 如可运行 UI，手动检查明日方舟右侧图标、打开窗口、无红点、右上角 `X` 关闭。

## Risk

- 游戏内公告 WebView 的 JS/CSS 文件名可能随发布变化；入口页面本身负责加载最新资源。
- 页面结构变动可能影响点击兜底，但官方 bridge 的 `close` 是主路径。
- 调查/活动类公告可能需要游戏账号 token；本任务明确不支持该能力。
- 不能把该窗口扩展成红点/unread 或账号态公告能力。
