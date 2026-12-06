# 明日方舟视觉资源 provider 对齐 - Design

## Decision

本任务不实现运行时动态背景/缩略图。结论是 Deferred / Limited-Go：Hypergryph public launcher API 已暴露 `get_main_bg_image`，可作为未来 Arknights visual assets provider 的公开数据契约；但当前 Starward 的背景切换与 HoYoPlay `GameId` 绑定较深，Arknights 是 GameBiz-only 路径，直接接入会扩大 UI/服务边界。

## Evidence

- `batch_proxy` 可请求 `get_main_bg_image`，响应包含 `main_bg_image.url`、`main_bg_image.md5`、`main_bg_image.video_url`。
- URL 指向公开 CDN `hg-utils-public.hycdn.cn`，不需要账号 token、cookie、真实设备 id 或本地启动器 blob。
- 现有 bundled fallback 已覆盖 Arknights：
  - `Assets/Image/bg_arknights.png`
  - `Assets/Image/icon_arknights.jpg`
  - `Assets/Image/thumbnail_arknights.jpg`
- `AppBackground` 已能在 `CurrentGameId == null` 时通过 `CurrentGameBiz` 使用 cached/fallback background。
- `GameLauncherPage.InitializeBackgameImageSwitcherAsync()` 在 `CurrentGameId is null` 时返回，说明当前动态背景切换仍是 HoYoPlay `GameId` 路径。

## Boundary

- Hypergryph visual assets provider 必须是 GameBiz-based，不能要求 HoYoPlay `GameId`。
- 静态 fallback 是权威兜底；动态资源只能作为可失败的增强。
- 公共 CDN/API 是唯一允许来源；不得依赖加密、私有或本地启动器 blob。
- HoYoPlay 背景资源路径和 HoYoPlay `GameId` 调用链保持不变。

## Future Shape

未来如果要实现，可拆成独立实现任务：

1. 在 `Starward.Core/Hypergryph` 增加 `get_main_bg_image` 模型和 client 方法。
2. 增加 GameBiz-based feature service，返回可选 visual asset URL + checksum。
3. 在 background/cache 层支持 GameBiz-only dynamic background，并保留 bundled fallback。
4. UI 初始化必须允许 `CurrentGameId == null`，且网络失败只记录日志并回退。

