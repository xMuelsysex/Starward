# 明日方舟战绩 contract 研究

## 问题

Arknights 是否存在 Starward 可以安全接入的 Hypergryph 官方战绩 API 或页面 contract，并据此启用 `GameRecordPage`？

## 代码库证据

- `GameFeatureConfig.arknights_cn` 目前只启用 `GameLauncherPage`、`GameSettingPage`、`GachaLogPage`。
- `MainView.UpdateNavigationView` 和导航 fallback 通过 `CurrentGameFeatureConfig.SupportedPages` 隐藏并拒绝未启用页面；因此 Arknights 当前不会进入 `GameRecordPage`。
- `GameRecordClient`、`HyperionClient`、`HoyolabClient`、`GameRecordService` 是 HoYo 专用路径，依赖 HoYo Cookie 身份、`GameRecordRole`、`DS`、`x-rpc-device_fp`、米游社/HoYoLAB role API 以及 HoYo record/daily-note endpoints。
- Account Center role/UID discovery 仅限当前显式 Account Center session 内使用 `GET https://ak.hypergryph.com/user/api/role/info` 和瞬栤凰 `x-account-token`、`x-role-token`、可选 `Cookie` 做 UID 校验/展示；它不是战绩 credential，也不是后台刷新 contract。

## 外部检索摘要

围绕以下方向检索官方公开 contract：

- `ak.hypergryph.com/user/api`
- 明日方舟 / Arknights 战绩、battle record、combat record
- Hypergryph Account Center API

结果：

- 官方站点 `https://ak.hypergryph.com` 提供游戏内容与新闻公告页面，未发现可作为玩家战绩 contract 的公开 API 或页面。
- 代码库当前已验证的 Account Center endpoint 仍然只覆盖 gacha 与 role info：
  - `GET https://ak.hypergryph.com/user/api/role/info`
  - `GET https://ak.hypergryph.com/user/api/inquiry/gacha/cate`
  - `GET https://ak.hypergryph.com/user/api/inquiry/gacha/history`
- 未发现稳定的公开官方战绩 API 或页面 contract。

## 决策

No-Go，截至 2026-05-26。

保持 `GameFeatureConfig.arknights_cn` 不包含 `GameRecordPage`。不要通过改造 HoYo `GameRecordService`、`GameRecordClient`、`HyperionClient`、`HoyolabClient`、`GameRecordRole`、HoYo Cookie、`DS`、`x-rpc-device_fp`、米游社或 HoYoLAB flow 实现 Arknights 战绩。

## 未来重新评估门槛

只有在单独任务证明以下内容后才能重新评估：

- 官方、稳定、公开可说明的 Hypergryph/Arknights 战绩 API 或页面；
- 请求 headers、credential 生命周期、response fields；
- 不需要持久化 token/Cookie/request headers 的安全刷新方式；
- 日志脱敏和持久化边界；
- 与 HoYo record clients 分离的 provider/service 设计；
- 在 contract 实现前保持 Arknights `GameRecordPage` 关闭的导航 gate 与测试。
