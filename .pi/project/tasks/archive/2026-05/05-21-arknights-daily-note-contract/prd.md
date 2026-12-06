# 明日方舟实时便笺 contract 研究

## Goal

研究 Hypergryph 是否存在实时便笺/状态 API；未验证前保持 `SupportDailyNote=false`。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P3

## Requirements

- 确认是否存在官方实时状态接口或页面。
- 不复用 BH3/Genshin/StarRail/ZZZ DailyNote 模型。
- 如需账号态，先完成 Account Center 角色/UID 边界研究。

## Acceptance Criteria

- [x] 研究结论说明可行性、数据字段和隐私风险。
- [x] 无 contract 时明确保持禁用。

## Out of Scope

- 猜测 stamina/理智接口。
- 保存账号 token。

## Research Result - 2026-05-26

- 结论：No-Go。未找到可安全接入的 Hypergryph/Arknights 官方实时便笺、理智、stamina 或 realtime status API/page contract。
- 保持 `GameFeatureConfig.arknights_cn.SupportDailyNote=false`；`DailyNoteButton` 继续只在 feature gate 开启且存在 HoYo `GameRecordRole` 时加载。
- 不复用 BH3/Genshin/StarRail/ZZZ `DailyNote` 模型、`GameRecordService`、`GameRecordRole`、`HyperionClient`、`HoyolabClient`、HoYo Cookie、`DS`、`x-rpc-device_fp` 或米游社/HoYoLAB daily-note flow。
- 当前 Account Center `/user/api/role/info` 只能作为显式 Account Center 会话内的 UID 校验/展示证据；已验证的 Account Center inquiry endpoints 覆盖 `diamond`、`gacha/cate`、`gacha/history`，不能推导为后台 daily-note refresh contract。
