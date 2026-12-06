# research: 明日方舟游戏内寻访记录读取来源

## Goal

研究 Starward 是否能像米哈游游戏一样，在明日方舟游戏启动或安装目录存在时，从游戏进程、本地文件、本地缓存或日志中读取可用于同步寻访记录的信息；若没有稳定来源，则明确维持鹰角个人中心 WebView 作为默认同步路径。

## What I Already Know

* 用户希望未来体验是：游戏启动时优先从游戏读取并录入寻访记录；游戏未启动时使用鹰角个人中心登录。
* 当前已实现的明日方舟寻访记录 MVP 使用鹰角个人中心 WebView 请求捕获作为默认入口。
* 现有研究表明，明日方舟寻访 API 需要 `x-account-token` 和 `x-role-token`，不同于米哈游游戏本地 WebCache 中保存 `authkey` URL 的模式。
* Starward 现有 HoYo 抽卡记录本地读取路径只覆盖原神、星穹铁道和绝区零的 `webCaches` 文件。

## Assumptions

* 不读取、持久化或打印敏感 token，除非后续研究证明有官方、稳定且安全的授权来源。
* 不通过注入游戏进程、抓包 HTTPS 明文、绕过 TLS、修改游戏文件等高风险方式获取凭据。
* 本任务先做研究和方案判定，不直接承诺实现自动切换。

## Requirements

* 调查明日方舟 Windows 客户端安装目录、运行时文件、缓存、日志中是否存在寻访记录 URL、账号中心 token、角色 token 或可换取寻访记录的稳定凭据。
* 对比 Starward 现有 HoYo WebCache 抽卡读取实现，明确哪些模式可以复用，哪些不适用于明日方舟。
* 输出可执行结论：可实现、不可实现，或需要用户提供样本文件继续验证。
* 若可实现，提出最小安全实现方案，包括启动态检测、读取来源、失败回退到 WebView 的逻辑。
* 若不可实现，记录原因，并把 WebView 登录保持为默认路径。

## Acceptance Criteria

* [ ] `research/` 中有针对游戏本地来源的研究记录。
* [ ] PRD 明确列出可行方案、不可行方案和安全边界。
* [ ] 若需要用户样本，说明需要哪些文件、如何脱敏、哪些内容不能提供。
* [ ] 若进入实现阶段，默认行为必须是：无法确认本地来源时回退到鹰角个人中心 WebView。

## Definition of Done

* 研究记录完整，足以让后续开发判断是否实现。
* 不引入未经验证的自动读取路径。
* 不保存、不记录 `x-account-token`、`x-role-token`、Cookie 等敏感凭据。
* 若代码变更被批准，构建通过并更新手动测试文档。

## Technical Approach

先做只读研究：

* 从现有代码确认 HoYo WebCache 读取依赖的文件路径和 URL 特征。
* 查找仓库中已有的明日方舟安装路径、启动进程、缓存目录相关逻辑。
* 基于已有 Account Center 研究确认当前 WebView 路线的安全边界。
* 如果本地来源不能从公开代码或仓库知识确认，则把后续工作限定为样本驱动验证。

## Out of Scope

* 不做游戏进程注入。
* 不做 HTTPS 中间人抓包或证书安装。
* 不修改明日方舟客户端文件。
* 不绕过鹰角登录、安全校验或风控。
* 不在没有稳定来源的情况下实现“游戏启动时自动读取”。

## Technical Notes

* Existing HoYo source: `src/Starward.Core/Gacha/GachaLogClient.cs`
* Current Arknights gacha client/service:
  * `src/Starward.Core/Gacha/Arknights/ArknightsGachaClient.cs`
  * `src/Starward/Features/Gacha/ArknightsGachaService.cs`
  * `src/Starward/Features/Gacha/ArknightsGachaCredentialWindow.xaml.cs`
* Prior research reference:
  * `.pi/project/tasks/archive/2026-05/05-04-arknights-module-parity/research/arknights-gacha-alternative-reading.md`

## Open Questions

* 是否有用户可提供的明日方舟安装目录缓存/日志样本用于脱敏分析。
