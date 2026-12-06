# Hypergryph 非国服渠道与 Endfield provider contract 研究

## Goal

分别验证 `arknights_global`、`arknights_bilibili`、`endfield_*` 的 provider/package/content contract。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P3

## Requirements

- 每个 GameBiz 必须有独立 appcode/channel/sub_channel/endpoint 证据。
- 不把 `arknights_cn` endpoint 复制到其他渠道或游戏。
- 未验证前保持 package/content/account-bound 能力禁用。

## Acceptance Criteria

- [x] 研究矩阵列出每个 GameBiz 的已验证/未验证能力。
- [x] 任何可行渠道都拆独立实现任务。

## Implementation Result - 2026-05-26

- 当前结论：No-Go。`arknights_global`、`arknights_bilibili`、`endfield_cn`、`endfield_global`、`endfield_bilibili` 均保持 known-but-disabled。
- 仓库内仅 `arknights_cn` 具备已验证 `LauncherIdentity`、本地可执行文件身份与 package/feed capability。
- Arknights Global / Bilibili / Endfield 的公开存在不等于 Starward provider contract；未证明 appcode/channel/sub_channel、package endpoint、feed payload、账号边界或本地安装身份前不得启用。
- 本次没有发现可直接拆实现的渠道；未来若证明某个渠道可行，必须按 GameBiz 单独拆实现任务。

## Out of Scope

- 批量启用 global/B 服/Endfield。
