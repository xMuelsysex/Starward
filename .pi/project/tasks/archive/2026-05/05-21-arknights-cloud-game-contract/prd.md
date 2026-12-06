# 明日方舟云游戏支持 contract 研究

## Goal

研究 Hypergryph/Arknights 是否存在 Starward 可接入的云游戏 contract。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P3

## Requirements

- 确认是否存在官方云游戏入口、协议、登录边界。
- 不复用 HoYo cloud game UI/API。
- 未验证前保持 `SupportCloudGame=false`。

## Acceptance Criteria

- [x] 研究结论明确是否可行和隐私风险。
- [x] 无 contract 时保持禁用。

## Implementation Result - 2026-05-26

- 当前结论：No-Go。未找到可用于 Starward 接入的 Hypergryph/Arknights CN 官方云游戏入口、Windows 客户端身份、进程名、注册表安装键或 WebView 协议 contract。
- Starward 现有云游戏代码是 HoYo 专用：`CloudGameService`、`CloudGameButton`、`CloudGameGachaWindow` 均使用 HoYo `GameId`、HoYo 云游戏进程/注册表/URL 或 HoYo 抽卡 URL。
- `arknights_cn` 必须保持 `SupportCloudGame=false`，并继续隐藏 Gacha 云游戏入口。
- 未来若支持云游戏，必须先证明官方 Hypergryph contract，并完成登录/隐私边界设计；不得嵌入第三方云游戏平台或保存 token/Cookie/WebView headers。

## Out of Scope

- 嵌入非官方网页。
- 处理账号 token。
