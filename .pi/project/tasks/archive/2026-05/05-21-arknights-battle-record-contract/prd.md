# 明日方舟战绩 contract 研究

## Goal

研究 Arknights 是否有可安全接入的官方战绩 API 或页面 contract。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P3

## Requirements

- 查找 Hypergryph 官方 Web/API 是否提供战绩能力。
- 不复用 `GameRecordService`、`HyperionClient`、`HoyolabClient` 的 HoYo cookie/role 模型。
- 若依赖角色/UID，必须等待 Account Center 角色/UID 研究结论。

## Acceptance Criteria

- [x] 研究记录明确有无官方 contract。
- [x] 没有 contract 时保持 `GameRecordPage` 对 Arknights 关闭。

## Out of Scope

- 爬取私有页面。
- 要求用户输入敏感 token。

## Research Result - 2026-05-26

- 结论：No-Go。未找到可安全接入的 Hypergryph/Arknights 官方战绩 API 或页面 contract。
- 保持 `GameFeatureConfig.arknights_cn` 不包含 `GameRecordPage`；现有导航会继续隐藏并拦截该页面。
- 不复用 `GameRecordService`、`GameRecordClient`、`HyperionClient`、`HoyolabClient`、`GameRecordRole`、HoYo Cookie、`DS`、`x-rpc-device_fp` 或米游社/HoYoLAB record flow。
- Account Center `/user/api/role/info` 只能作为当前 Account Center session 内的 UID 校验/展示证据，不能作为战绩 credential 或后台刷新 contract。
