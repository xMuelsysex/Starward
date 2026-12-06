# 明日方舟 SelfQuery contract 研究

## 问题

Arknights 是否存在 Starward 可以安全接入的 Hypergryph 官方自助查询 API 或页面 contract，并据此启用 `SelfQueryPage`？

## 代码库证据

- `GameFeatureConfig.arknights_cn` 当前只启用 `GameLauncherPage`、`GameSettingPage`、`GachaLogPage`，不包含 `SelfQueryPage`。
- `MainView.UpdateNavigationView` 和导航 fallback 通过 `CurrentGameFeatureConfig.SupportedPages` 隐藏并拒绝未启用页面；因此 Arknights 当前不会进入 `SelfQueryPage`。
- `SelfQueryPage` 只按 `hk4e`、`hkrpg`、`nap` 分支显示查询列表和统计，不含 Arknights 分支。
- `SelfQueryClient.InitializeAsync(...)` 只接受 HoYo 自助查询 URL：
  - `https://webstatic.mihoyo.com/csc-service-center-fe/index.html`
  - `https://webstatic.mihoyo.com/static/mihoyo-new-csc-service-hall-fe/index.html`
  - `https://cs.hoyoverse.com/csc-service-center-fe/index.html`
  - `https://cs.hoyoverse.com/static/hoyoverse-new-csc-service-hall-fe/index.html`
- `SelfQueryClient` 请求 Mihoyo/Hoyoverse API prefixes：
  - `https://public-operation-hk4e.mihoyo.com`
  - `https://api-takumi.mihoyo.com`
  - `https://public-operation-nap.mihoyo.com`
  - `https://public-operation-*-sg.hoyoverse.com`
- `SelfQueryService` 和数据库表/类型只覆盖 Genshin、StarRail、ZZZ query items；没有 Arknights query type、model 或 storage contract。

## 官方页面和 bundle 检查

检查官方 Account Center 页面：

- `https://ak.hypergryph.com/user/headhunting`
- 当前页面加载公开 bundle：`https://web.hycdn.cn/arknights/user/index.842215.js`

对该 bundle 扫描 route/API 字符串后，发现的 API roots 为：

- `/api/inquiry`
- `/api/role`
- `/api/gift`
- `/api/privacy/detail`
- `/api/privacy/stats`

已知 inquiry 调用覆盖：

- `/api/inquiry/diamond`
- `/api/inquiry/gacha/cate`
- `/api/inquiry/gacha/history`

未发现 HoYo self-query 等价 API contract：

- 没有 `/common/*_self_help_query` 或 `/common/*_self_help_inquiry` 路径。
- 没有 Arknights 查询类型、消费流水、道具流水或账户流水 response model。
- `self` / `query` 字符串只来自构建/runtime 代码和普通查询语义，不能构成接口 contract。

## 决策

No-Go，截至 2026-05-26。不创建实现任务。

保持 `GameFeatureConfig.arknights_cn.SupportedPages` 不包含 `SelfQueryPage`。不要通过改造 HoYo `SelfQueryPage`、`SelfQueryService`、`SelfQueryClient`、Genshin/StarRail/ZZZ query tables、HoYo self-help URL auth query、Mihoyo/Hoyoverse public-operation hosts、HoYo Cookie 或 HoYoLAB/Miyoushe flow 实现 Arknights 自助查询。

## 隐私和安全风险

- SelfQuery 是账号态流水能力，通常需要可刷新或可重放的账号查询 credential。
- 当前 Arknights Account Center credentials (`x-account-token`、`x-role-token`、可选 `Cookie`) 只允许在用户显式 Account Center 会话中用于当前 gacha sync；不得保存、打印、导出或泛化为 self-query credential。
- `/user/api/role/info` 的 UID/name/channelId 只能作为当前会话内校验/展示数据；不得作为 authorization、daily-note、battle-record 或 SelfQuery 输入。

## 未来重新评估门槛

只有在单独任务证明以下内容后才能重新评估：

- 官方、稳定、公开可说明的 Hypergryph/Arknights self-query API 或页面；
- 请求 headers、credential 生命周期、response fields、pagination/retention 规则；
- 不需要持久化 token/Cookie/request headers 的安全刷新方式，或经过明确安全设计的用户可见 consent/persistence 边界；
- 独立 Arknights provider/model/storage 设计；
- 日志脱敏和持久化边界；
- 在 contract 实现前保持 Arknights `SelfQueryPage` 关闭的 capability gate 与测试。
