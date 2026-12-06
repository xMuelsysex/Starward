# 明日方舟实时便笺 contract 研究

## 问题

Arknights 是否存在 Starward 可以安全接入的 Hypergryph 官方实时便笺、理智、stamina 或账号状态 API/page contract，并据此启用 `SupportDailyNote`？

## 代码库证据

- `GameFeatureConfig.arknights_cn` 当前只启用 `GameLauncherPage`、`GameSettingPage`、`GachaLogPage`，没有设置 `SupportDailyNote`。
- `DailyNoteButton` 在 `GameFeatureConfig.FromGameId(CurrentGameId).SupportDailyNote` 为 false 时直接返回，不加载任何实时便笺。
- `DailyNoteButton` 当前分支只覆盖 BH3/Genshin/StarRail/ZZZ，依赖 HoYo `GameRecordService`、`GameRecordRole`、HoYo Cookie/role 模型和各游戏专属 daily-note DTO。
- `GameRecordService`、`HyperionClient`、`HoyolabClient` 是 HoYo 专用 record/daily-note 路径，不能作为 Hypergryph/Arknights Account Center contract。
- Account Center role/UID discovery 只证明 `GET https://ak.hypergryph.com/user/api/role/info` 可在当前显式 Account Center session 内提供 UID/name/channelId 校验或展示；它不是 daily-note credential，也不是后台刷新 contract。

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

未在 bundle 中发现以下 daily-note 相关字段或路由：

- `理智`
- `sanity`
- `stamina`
- `便笺`
- `realtime`
- `daily`

未登录探测结果：

- `https://ak.hypergryph.com/user/api/role/info` 返回 JSON `UN_LOGIN`，符合已知 Account Center API 行为。
- `https://ak.hypergryph.com/user/api/inquiry/diamond` 返回 JSON `UN_LOGIN`，符合已知 inquiry API 行为。
- 猜测路径 `https://ak.hypergryph.com/user/api/daily`、`/user/api/status`、`/user/api/sanity` 返回 SPA HTML，而不是 API JSON；这不能作为 contract。

## 决策

No-Go，截至 2026-05-26。

保持 `GameFeatureConfig.arknights_cn.SupportDailyNote=false`。不要通过改造 HoYo `DailyNoteButton`、`GameRecordService`、`GameRecordRole`、`HyperionClient`、`HoyolabClient`、HoYo Cookie、`DS`、`x-rpc-device_fp`、米游社或 HoYoLAB flow 实现 Arknights 实时便笺。

## 隐私和安全风险

- 实时便笺属于账号态能力，天然需要可刷新账号状态的 credential。
- 当前 Arknights Account Center gacha credentials (`x-account-token`、`x-role-token`、可选 `Cookie`) 只允许在用户显式 Account Center 会话中用于当前 gacha sync；不得保存、打印、导出或泛化为 daily-note refresh token。
- `/user/api/role/info` 的 UID/name/channelId 只能作为当前会话内校验/展示数据；不得作为 authorization、daily-note、battle-record 或 SelfQuery 输入。

## 未来重新评估门槛

只有在单独任务证明以下内容后才能重新评估：

- 官方、稳定、公开可说明的 Hypergryph/Arknights realtime status/daily-note API 或页面；
- 请求 headers、credential 生命周期、response fields；
- 不需要持久化 token/Cookie/request headers 的安全刷新方式，或经过明确安全设计的用户可见 consent/persistence 边界；
- 日志脱敏和持久化边界；
- 与 HoYo daily-note clients 分离的 provider/service 设计；
- 在 contract 实现前保持 Arknights `SupportDailyNote=false` 的 capability gate 与测试。
