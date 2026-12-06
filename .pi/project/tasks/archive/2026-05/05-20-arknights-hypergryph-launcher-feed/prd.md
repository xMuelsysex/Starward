# 明日方舟启动器公告资讯 feed

## Goal

在明日方舟（国服 `arknights_cn`）启动器页面接入 Hypergryph 官方启动器公开内容接口，展示官方启动器的轮播图、公告/资讯 feed，并通过外部浏览器打开对应链接；同时保持与 HoYoPlay 公告、红点、游戏内公告窗口逻辑隔离。

## User Value

- 明日方舟用户能在 Starward 启动器页面看到与官方启动器一致或等价的活动/公告/资讯入口。
- Starward 不再因为明日方舟没有 HoYoPlay `GameId` 而隐藏所有启动器 feed 内容。
- 开发侧有清晰边界：Hypergryph feed 使用独立 client/provider，不误用米哈游公告 URL、战绩 UID 或红点接口。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`（补全明日方舟与米哈游游戏差异清单）
- Priority: P1
- Scope: implementation follow-up from the platform difference matrix.

## Confirmed Facts From Repository

- `GameFeatureConfig.arknights_cn` 当前开放：
  - `GameLauncherPage`
  - `GameSettingPage`
  - `GachaLogPage`
- `arknights_cn` 当前未开启 `InGameNoticesWindow`，不应直接打开现有 HoYo 游戏内公告窗口或红点逻辑。
- `GameBannerAndPost` 当前通过 `HoYoPlayService.GetGameContentAsync(CurrentGameId)` 获取轮播图/资讯；明日方舟没有 HoYoPlay `LauncherId`，不能直接复用该 API 路径。
- `GameNoticeService` / HoYo 公告红点路径依赖米哈游公告接口、战绩 UID 或注册表 UID，不适用于 Hypergryph 游戏。
- `HypergryphClient` 已存在，封装了 Hypergryph 官方 API 调用，目前主要包含 `api/game/get_latest` 包体接口。
- 历史研究已验证 Hypergryph 官方启动器内容接口：
  - `POST https://launcher.hypergryph.com/api/proxy/web/batch_proxy`
  - 可请求 `get_main_bg_image`、`get_banner`、`get_announcement`、`get_url_config` 等 kind。
- Hypergryph 内容接口使用明日方舟国服参数：
  - `appcode`: `GzD1CpaWgmSq1wew`
  - `channel`: `"1"`
  - `sub_channel`: `"1"`
  - `language`: `zh-cn`
  - `platform`: `Windows`
  - `source`: `launcher`
- `get_banner` 已验证返回官方启动器 banner 图片和跳转链接。
- 2026-05-20 复核当前官方接口响应：
  - `get_banner` 返回 3 条 banner，字段包含 `url`、`jump_url`、`need_token`。
  - `get_announcement` 当前返回空分组；官方 Web 前端代码仍支持 `tabName` + `announcements[]` 结构。
  - `get_announcement` 预期条目字段包括 `content`、`jump_url`、`need_token`、`start_ts`。
- 官方启动器前端对 banner / announcement 的点击都通过 native bridge `openUrl` 打开；Starward P1 使用系统外部浏览器打开 `jump_url`，不传账号 token。

## Requirements

- 为明日方舟国服新增 Hypergryph launcher feed 获取路径。
- 使用官方公开 `batch_proxy` 内容接口获取启动器展示内容。
- 在 Starward 启动器页面展示明日方舟 feed：
  - 轮播/banner 图片；
  - 公告/资讯列表或分组；
  - 点击后使用系统外部浏览器打开官方链接。
- 允许 Hypergryph feed 以 banner-only 形式显示：当 banner 有内容但 announcement 为空时，应显示 banner，并隐藏公告/资讯列表区域或保持安全空态。
- 设计和实现必须隔离 HoYoPlay 与 Hypergryph 内容来源：
  - 不把 `GameId` / `LauncherId` 强行映射到明日方舟；
  - 不调用 HoYoPlay `GetGameContentAsync` 获取明日方舟内容；
  - 不调用现有 HoYo `GameNoticeService` 红点接口；
  - 不开启现有 HoYo `InGameNoticesWindow` 语义。
- 尽量复用现有 `GameBannerAndPost` UI 布局和 `GameBanner` / `GamePostGroup` 等展示模型，前提是不会污染 HoYoPlay contract。
- 若 Hypergryph 响应模型与 HoYoPlay 模型差异明显，应新增小型转换层或独立 provider，保持 UI 只依赖可展示的通用 feed 数据。
- 网络失败、解析失败或接口返回完全空内容时，启动器页面应静默隐藏 feed 或保留当前安全空态，不影响启动/安装/设置等核心功能；单独空 announcement 不应阻止 banner 展示。
- 缓存策略应与现有启动器内容相近：短时内存缓存即可；不硬编码具体活动图片 URL 或公告 URL。
- 日志不得输出敏感信息；本接口不需要账号 token、Cookie、设备 ID、私有签名或注入能力。

## Acceptance Criteria

- [ ] 明日方舟国服启动器页面能加载 Hypergryph 官方 launcher banner/feed 内容。
- [ ] 当前官方接口仅返回 banner、announcement 为空时，页面仍能显示 banner，公告/资讯区域隐藏或保持安全空态。
- [ ] banner 和公告/资讯点击后通过外部浏览器打开对应官方链接。
- [ ] `arknights_cn` 不再尝试走 HoYoPlay launcher content API。
- [ ] `arknights_cn` 不开启或误用 HoYo 游戏内公告窗口、HoYo 公告红点、战绩 UID 查询逻辑。
- [ ] HoYoPlay 游戏现有 banner/post/公告红点行为保持不变。
- [ ] Hypergryph 内容接口有明确 typed model 或转换层，避免 UI 直接解析散乱 JSON。
- [ ] 网络异常、接口字段缺失、空 banner/空公告不会导致启动器页面崩溃。
- [ ] 实现不保存、不打印、不请求账号 token、Cookie、设备 secret 或真实设备 ID。
- [ ] 代码通过项目可用的格式、构建或测试验证。

## Out of Scope

- 不实现独立 Hypergryph 游戏内公告窗口。
- 不实现公告红点、未读状态或本地已读记录。
- 不嵌入 Hypergryph 官方启动器 Web UI。
- 不研究或接入账号登录、角色/UID、战绩、实时便笺或 SelfQuery。
- 不支持未验证的 `arknights_global`、B 服或 Endfield feed。
- 不硬编码当前活动 CDN 图片/跳转 URL 作为长期数据源。

## Implementation Notes

- 优先考虑在 `Starward.Core.Hypergryph` 中补充内容接口模型和 client 方法，或新增 Hypergryph launcher content 专用类型。
- 优先考虑在 `Starward/Features/GameLauncher` 层增加 provider/branch，把 HoYoPlay content 与 Hypergryph content 显式分离。
- 如果复用 `GameBannerAndPost`，应让数据加载逻辑基于游戏平台/`GameBiz` 分派，而不是让 UI 控件直接散落多个 API 细节。
- 保持 KISS：P1 只做启动器 feed 展示和外部链接打开；红点、独立窗口、未读状态留给后续任务。

## Decisions

- 当前官方接口允许 banner-only feed：banner 有内容但 announcement 为空时仍显示 banner。
- P1 忽略官方响应里的 `need_token` 登录桥接语义，只用系统外部浏览器打开公开 `jump_url`。

## Open Questions

- 公告/资讯为空时，现有 `GameBannerAndPost` UI 布局应采用最小改造隐藏右侧列表，还是抽出通用 feed 视图模型后同时支持 HoYo/Hypergryph 两种空态？
