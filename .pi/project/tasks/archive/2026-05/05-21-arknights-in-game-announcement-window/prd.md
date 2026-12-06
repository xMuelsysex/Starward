# 明日方舟独立游戏公告窗口

## Goal

研究并设计 Hypergryph/Arknights 独立公告窗口能力；不得复用 HoYo `GameNoticeWindow`、HoYo 公告 URL、HoYo WebView JS 注入语义、公告红点或战绩 UID 逻辑。

本任务采用 contract-first：先证明 Hypergryph 存在稳定、公开、可直接阅读的公告首页/公告中心 URL contract；若无法证明，则明确结论为暂不实现独立窗口，继续使用已完成的 P1 launcher feed + 外部浏览器打开语义。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P2

## Relationship to P1 Launcher Feed

已完成的 P1 子任务 `05-20-arknights-hypergryph-launcher-feed` 解决的是启动器页面 banner/feed 展示：

- 调用 Hypergryph public `batch_proxy`。
- 请求 `get_banner` / `get_announcement`。
- 在 `GameBannerAndPost` 中展示 banner 和公告/资讯列表。
- 点击 feed item 时使用外部浏览器打开公开 `jump_url`。

本任务解决的是另一个能力：

- 是否存在独立公告窗口 / 公告中心 URL contract。
- 若存在，是否可以用 Starward 内部 Hypergryph 专用窗口直接阅读。
- 若不存在，不重复 P1 feed，也不退化成另一个外链按钮。

## Research Gate C: Implementation Threshold

只有同时满足以下条件，才允许进入最小窗口实现：

- 存在稳定官方公告首页 / 公告中心 URL，而不是某一条公告的第一条 `jump_url`。
- URL 来自官方 launcher contract，例如 `batch_proxy get_url_config`、`get_announcement` 或官方 launcher web JS 使用方式。
- URL 是公开 `http/https`。
- 不需要账号 token、Cookie、device secret、真实 device id 或私有签名。
- 不需要模拟官方 native bridge / HGJsBridge。
- 不需要 JS 注入即可阅读主要公告内容。
- WebView2 可直接加载并显示主要内容。
- 可定义明确的官方公告 URL pattern / allowed hosts。
- 失败时可以安全 fallback 到系统浏览器打开同一个官方公告首页 URL。

若不满足以上条件，任务结论应为 No-Go：暂不实现独立窗口，保留 P1 feed + 外部打开。

## Requirements

- 确认 Hypergryph 是否存在适合 Starward 内部窗口直接打开的官方公告首页 / 公告中心 URL contract。
- 证据来源优先级：
  1. `batch_proxy get_url_config`。
  2. `batch_proxy get_announcement`。
  3. 官方 launcher web JS 对 URL 的使用方式。
  4. 有限公开网络实测。
- 研究阶段允许有限访问公开接口和公开页面，但不得发送账号态、Cookie、device secret、真实 device id、私有签名或模拟 bridge。
- 研究阶段先用临时公开请求验证 `get_url_config`；只有确认存在有价值的稳定公告中心 URL 后，才考虑将其类型化进产品代码。
- 若满足 Research Gate C 且实现范围很小，可在本任务内实现最小 Hypergryph 专用公告窗口。
- 若进入实现，必须新增 Hypergryph 专用 service/window；不把公告窗口 URL 发现混入 P1 `HypergryphLauncherContentService`。
- 若进入实现，入口视觉位置放在 launcher feed 的“活动 / 公告 / 资讯”栏右侧，和 HoYo 游戏位置一致，但逻辑必须独立。
- banner-only 时不显示独立公告窗口入口。
- 右侧入口只打开稳定官方公告首页 / 公告中心 URL；不打开第一条公告、不打开当前 tab 第一条、不退化成外链快捷按钮。
- 若进入实现，WebView 完全禁止 JS 注入，只能使用 WebView2 原生事件处理导航、失败和外链。
- 若进入实现，WebView 内只允许研究确认的官方公告 URL pattern；其他 `http/https` 用系统浏览器打开；非 `http/https` 阻止。
- 若进入实现，WebView 初始化或主页面加载失败时，fallback 到系统浏览器打开同一个官方公告首页 URL，然后关闭窗口。
- 若进入实现，同一主窗口只允许一个 Hypergryph announcement window；重复点击激活已有窗口。
- 不复用 `GameFeatureConfig.InGameNoticesWindow`；按钮是否显示由 Hypergryph provider/service 是否解析出满足 Research Gate C 的公告首页 URL 决定。

## Acceptance Criteria

- [ ] 产出 `research/announcement-window-contract.md`，记录证据、公开请求、URL 来源、allowed hosts、WebView 可读性和 Go / No-Go 结论。
- [ ] 文档或实现明确说明 Hypergryph 公告窗口的数据来源和 URL contract。
- [ ] 若 No-Go，明确说明原因，并确认继续使用 P1 feed + 外部浏览器打开。
- [ ] 若 Go 并实现窗口，新增 Hypergryph 专用 service/window，不复用 HoYo `GameNoticeWindow` / `GameNoticeService` / `GameNoticeClient`。
- [ ] `arknights_cn` 不进入 HoYo `GameNoticeWindow` / `GameNoticeClient.GetGameNoticeUrl` / `GameNoticeClient.IsNoticeAlertAsync` 路径。
- [ ] 不开启 `GameFeatureConfig.InGameNoticesWindow` 来表达 Arknights 公告窗口能力。
- [ ] 没有账号 token、Cookie、device secret、真实 device id 或私有签名参与公告窗口。
- [ ] 如果实现窗口，WebView 不调用 `ExecuteScriptAsync`，不模拟 HGJsBridge/native bridge。
- [ ] 如果实现窗口，banner-only 时不显示入口。
- [ ] 如果实现窗口，构建验证通过，并确认 HoYoPlay 游戏现有公告窗口/红点行为不变。

## Out of Scope

- 公告红点/未读状态；对应任务：`05-21-arknights-announcement-red-dot-contract`。
- 账号绑定公告、个性化公告、登录态公告。
- WebView JS 注入、DOM 修改或模拟官方启动器 native bridge。
- 使用 HoYo SDK 公告 URL、HoYo 战绩 UID、HoYo 注册表 UID 或 HoYo `getAlertAnn`。
- 把某条公告 `jump_url` 包装成公告中心入口。
- 自制重复 P1 feed 的公告列表窗口。
- 随便使用普通官网新闻页替代 launcher contract，除非该 URL 被官方 launcher contract 引用。

## Decisions Confirmed by Grill

- 允许最终结论为暂不实现独立窗口。
- 实现窗口的最低门槛是 Research Gate C。
- 允许有限公开网络实测，但不带账号态、不模拟 bridge、不高频抓取。
- 先做 C 阶段研究；只有研究记录给出 Go，才进入 B 阶段实现。
- 入口放在“活动 / 公告 / 资讯”栏右侧；banner-only 时不显示。
- 右侧入口打开稳定官方公告首页 / 公告中心 URL；没有全局 URL 时不显示按钮。
- 完全禁止 JS 注入。
- WebView 导航只允许研究确认的官方公告 URL pattern 留在窗口内。
- WebView 失败 fallback 到系统浏览器打开同一个官方公告首页 URL。
- 同一主窗口只允许一个 Hypergryph announcement window。
- 不复用 `InGameNoticesWindow`，由 Hypergryph provider/service 决定入口显示。

## Completion Note (2026-05-21)

研究报告已产出：`research/announcement-window-contract.md`。

最终结论为 **No-Go**：当前没有从 `batch_proxy get_url_config`、`batch_proxy get_announcement` 或官方 launcher web JS 使用方式中证明稳定公告首页 / 公告中心 URL contract。`get_url_config` 仅返回充值 `payment_url`；`get_announcement` 仅返回单条公告/新闻 `jump_url`；公开官网 `https://ak.hypergryph.com/news` 未被 launcher contract 引用，不能作为替代。

因此本任务不写产品代码，不新增 Hypergryph 公告窗口，继续保留 P1 launcher feed + 系统外部浏览器打开 `jump_url` 的行为。`arknights_cn` 继续不使用 HoYo `GameNoticeWindow` / `GameNoticeClient` / `IsNoticeAlertAsync` 路径，也不启用 `GameFeatureConfig.InGameNoticesWindow`。

## Follow-up Task Recorded (2026-05-22)

在本任务的后续 grill session 中确认：鹰角游戏后续不止明日方舟，需要一个类似 HoYoPlay 但保持鹰角专用、contract-first 的平台框架。该框架不属于本公告窗口 No-Go 任务的实现范围，已记录为父级差异 Epic 的下一个附属任务：

- Follow-up: `.pi/project/tasks/05-22-hypergryph-game-platform-framework`
- Title: 鹰角游戏专用平台框架
- Scope: 新增 `HypergryphGameDescriptor` / `HypergryphGameCapability` / `HypergryphGameRegistry` / identity 模型；第一阶段只接入已验证的 `arknights_cn` package metadata、package install 和 launcher feed 能力；未验证游戏 known 但 capability 全部关闭；保留 `HypergryphGameId` 兼容过渡。
