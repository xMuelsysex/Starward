# 森空岛明日方舟个人数据查询

## Goal

在 Starward 中评估并规划通过森空岛 App/相关官方接口查询明日方舟个人数据，优先关注“角色练度”展示，后续作为 Starward 的一个功能入口实现。

## User Value

- 用户可以在 Starward 内查看自己的明日方舟账号角色练度数据，不需要手动整理角色等级、精英化、潜能、技能或模组信息。
- 若接口可用，Starward 可以复用官方数据来源，减少导入成本。

## Confirmed Facts

- 项目已支持 Hypergryph/明日方舟相关能力，包括启动器内容和明日方舟抽卡记录同步。
- 现有明日方舟抽卡同步使用 `ak.hypergryph.com` Account Center WebView 请求捕获 `x-account-token`、`x-role-token` 和可选 Cookie，并规定这些敏感凭据只能作为瞬时输入，不能持久化、记录日志或导出。
- 现有 `ArknightsGachaClient.GetRoleInfoAsync` 只获取 `/user/api/role/info` 返回的 UID、昵称和渠道 ID，不包含角色练度。
- 现有规格明确：未经验证的官方接口不得启用；账号 token/cookie/device secret 等敏感信息不得写入日志、数据库、配置、导出或截图。
- 用户目标是“查询明日方舟个人数据，查询角色练度”，并希望后续做成 Starward 功能。
- 用户提供 `FrostN0v0/nonebot-plugin-skland` 作为参考实现；该仓库为 MIT License，可作为接口研究线索。
- 参考实现当前 commit `9c38038fc45dac06205c792ff6b9adf6c61864bf` 中，森空岛 API 基础地址为 `https://zonai.skland.com/api/v1`，明日方舟角色卡片接口为 `GET /game/player/info?uid={uid}`。
- 参考实现的森空岛请求需要 `cred` 请求头、`sign` 签名头和 `timestamp/platform/dId/vName` 等签名上下文字段；签名算法以 `cred.token` 对路径、查询或 body、时间戳和签名头 JSON 做 HMAC-SHA256，再对 hex digest 做 MD5。
- 参考实现的登录链路包含 Hypergryph OAuth token -> `as.hypergryph.com/user/oauth2/v2/grant` -> `zonai.skland.com/api/v1/user/auth/generate_cred_by_code` 生成森空岛 `cred/token`，并有 `auth/refresh` 刷新 token。
- 参考实现的 `ArkCard` 数据模型包含 `status`、`assistChars`、`chars`、`skins`、`recruit`、`campaign`、`tower`、`routine`、`building`、`equipmentInfoMap`、`charInfoMap`；其中 `chars` 的角色练度字段包括 `charId`、`level`、`evolvePhase`、`potentialRank`、`mainSkillLvl`、`skills[].specializeLevel`、`equip[].level/locked`、`favorPercent`、`defaultSkillId`、`defaultEquipId`。
- 用户补充 `gxy12345/arknights-plugin` 作为第二个参考实现；该仓库为 MIT License，可用于交叉验证接口和字段。
- 第二参考实现当前 commit `28e35e0810bbbac8f7c36b1efe67a15972a095a5` 同样使用 `https://zonai.skland.com/api/v1/game/player/info?uid={uid}` 作为游戏详情/练度数据源，并用 `charInfoMap`、`chars`、`equipmentInfoMap` 渲染单个干员练度、练度列表、练度面板和练度分析。
- 第二参考实现补充列出了森空岛养成计算相关接口：`GET /game/cultivate/info`、`GET /game/cultivate/player?uid={uid}`、`GET /game/cultivate/character?characterId={characterId}`，可作为后续材料/养成计算功能候选，但不进入角色练度 MVP。
- 第二参考实现的扫码/OAuth 链路包含 `gen_scan/login`、`scan_status`、`token_by_scan_code`、`oauth2/v2/grant` 和 `generate_cred_by_code`；其中使用 `web/v1/user/auth/generate_cred_by_code`，与第一参考实现的 `api/v1/user/auth/generate_cred_by_code` 需要后续实测确认采用哪个入口。
- 2026-06-03 最小实测确认：扫码链路 `gen_scan/login` -> `scan_status` -> `token_by_scan_code` -> `oauth2/v2/grant` 可用；`api/v1/user/auth/generate_cred_by_code` 与 `web/v1/user/auth/generate_cred_by_code` 均返回 `cred/token`。
- 2026-06-03 最小实测确认：`api/v1` 与 `web/v1` 生成的 `cred/token` 都可用于签名请求 `GET /api/v1/game/player/binding` 和 `GET /api/v1/game/player/info?uid={uid}`。
- 2026-06-03 最小实测确认：Android 风格签名头 `User-Agent=Skland/1.32.1 ... Okhttp/4.11.0` 且 `platform/dId/vName` 为空可用；iOS 风格 `platform=1`、`dId=""`、`vName=1.21.0` 也可用。MVP 推荐采用 Android 空字段组合，避免 web origin 和设备指纹复杂度。
- 2026-06-03 最小实测确认：`/game/player/info?uid=` 返回 `status`、`chars`、`charInfoMap`、`equipmentInfoMap`；样例账号脱敏统计为 `chars=396`、`charInfoMap=398`、`equipmentInfoMap=802`，`chars[0]` 含 `charId/defaultEquipId/defaultSkillId/equip/evolvePhase/favorPercent/gainTime/level/mainSkillLvl/potentialRank/rarity/skills/skinId` 等 MVP 所需字段。

## Requirements

- 先完成接口可行性和产品范围规划，再进入实现。
- 仅使用官方/森空岛相关接口证据；不绕过风控、不破解签名、不要求用户提供账号密码。
- 对抓包资料中的 token、cookie、手机号、设备号、UID、角色名等敏感信息要求脱敏。
- 森空岛登录入口采用扫码/OAuth 链路，不采用用户手动粘贴 `cred/token` 作为主要流程。
- 若接口需要登录态，登录凭据必须遵循现有明日方舟抽卡同步的安全边界：瞬时使用，不持久化、不日志、不导出。
- 参考第三方实现时只能复用公开协议形态、模型字段和 MIT 许可允许的代码片段；不能把第三方实现视为已验证官方契约，Starward 启用前仍需要基于脱敏抓包或最小实测确认。
- 允许在 Starward 中实现森空岛公开请求签名算法，用于已验证的官方/森空岛接口请求；不得实现设备指纹绕过、不得保存真实设备 secret、不得伪造长期设备身份。
- MVP 应聚焦明日方舟国服个人角色练度；其他服务器、自动签到、好友/公会/论坛、养成材料计算等森空岛功能暂不纳入，除非用户后续确认。
- MVP 展示账号概览、角色名/稀有度/职业、等级/精英化/潜能/信赖、技能等级/专精、默认模组/模组等级，并支持职业、稀有度、搜索和练度排序。
- 森空岛个人数据页面应作为 Starward 内与“抽卡记录 / 游戏设置 / 游戏截图”同级的独立页面入口，入口名称为“森空岛”，不放在游戏启动页顶部操作区，也不显示“启动游戏”主操作。
- 页面视觉采用“森空岛风格 + Starward 原生实现”：接近森空岛的信息层级和卡片感，但不复制森空岛 App 专有 UI 资产。

## Acceptance Criteria

- [x] 明确 MVP 展示哪些角色练度字段。
- [x] 明确数据来源、认证方式和敏感信息处理边界。
- [x] 基于抓包、参考实现或公开证据确认森空岛角色练度接口是否可用，以及是否需要请求签名/设备参数。
- [x] 形成 `design.md`，说明 Starward 中的功能边界、数据流、模型、UI 入口和失败处理。
- [x] 形成 `implement.md`，列出实现顺序、验证命令、手动验证点和回滚点。
- [ ] 在实现前由用户确认规划。

## Out of Scope for Initial Planning

- 自动签到、论坛/动态、好友、基建、仓库、材料规划/养成计算等非角色练度功能。
- 破解、逆向绕过签名、模拟真实设备风控、保存长期账号凭据。
- 国际服或 B 服森空岛等未确认数据源。

## Open Questions

无阻塞实现的开放问题。后续扩展项包括养成计算、理智/日常周常、长期会话缓存、B 服/国际服支持等，均不进入 MVP。
