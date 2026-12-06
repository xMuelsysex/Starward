# 明日方舟硬链接安装支持风险研究

## Goal

研究 Hypergryph 包体/安装布局是否适合硬链接支持，避免数据损坏。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P3

## Requirements

- 分析 Arknights 安装目录、更新流程、文件覆盖方式。
- 确认硬链接对更新/修复/卸载是否安全。
- 未验证前保持 `SupportHardLink=false`。

## Acceptance Criteria

- [x] 研究结论说明风险和是否值得实现。
- [x] 需要实现时拆单独任务并包含回滚策略。

## Implementation Result - 2026-05-26

- 当前结论：No-Go。`arknights_cn` 继续保持 `SupportHardLink=false`。
- 现有硬链接优化依赖 HoYo `GameId`、任务文件级 MD5、同游戏不同服安装路径和 RPC 安装任务文件列表；不能直接套到 Hypergryph。
- 当前 Hypergryph package contract 只证明 `pkg.packs[]` 分包 URL/MD5/size，可用于下载校验；尚未证明最终安装文件级 manifest、更新覆盖规则、修复选择规则或可硬链接的稳定相对路径。
- 若未来实现，必须单独拆任务，先证明文件级 manifest 与更新/修复语义，并包含 allowlist/exclusion、写前/失败回滚和跨版本校验策略。

## Out of Scope

- 直接启用 HoYo hardlink 逻辑。
