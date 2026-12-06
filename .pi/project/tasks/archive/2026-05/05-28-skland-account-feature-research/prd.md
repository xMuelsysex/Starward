# 森空岛鹰角账号功能研究

## Goal

对比米游社/HoYoLAB 已有战绩、实时便笺、账号态页面、SelfQuery 等能力，研究森空岛/Hypergryph 账号 API 的官方 contract、签名/设备/授权边界、隐私风险和可实现范围，判断鹰角账号态功能是否能安全向 HoYoPlay 对齐。

## HoYo Baseline

- HoYoPlay 游戏在 Starward 中可通过 Hyperion/HoYoLAB cookie/account APIs 支持游戏战绩、实时便笺、部分账号态 gacha sync、SelfQuery、授权登录/账号切换等。
- 这些能力有 HoYo-specific login/cookie/UID/client contract 和现有 UI/service 边界。

## Hypergryph Current Status

- `.pi/project/spec/backend/hypergryph-launcher-content.md` 已记录 Skland public community entry Limited-Go：`https://www.skland.com/game/arknights` / `endfield` 可作为公开 Web 导航。
- 匿名 `https://zonai.skland.com/web/v1/game` 可读作 public config，但不证明 account/game-record/daily-note/feed capability。
- Skland feed/bulletin/recommendation/player/attendance/account endpoints 当前表现为签名或登录要求；直接 backend replay No-Go。
- Arknights Account Center gacha sync 已单独实现且仅 `arknights_cn` Go；本任务不得混淆 gacha credential 与 Skland account capabilities。

## Research Requirements

- 梳理 HoYo 当前账号态功能清单，并映射可能的 Skland/Hypergryph 对应物：战绩、实时便笺/体力、签到/attendance、角色绑定、公告/社区 feed、账号信息、SelfQuery 类能力。
- 研究官方 Web/App flow：登录方式、token/cookie 来源、刷新机制、签名字段、device id/did、platform/vname/timestamp/sign 的生成与隐私边界。
- 明确哪些接口可匿名公开读取，哪些需要登录，哪些需要设备签名或前端临时 token。
- 判断是否存在可由 Starward 合法、安全、用户同意地实现的最小账号态能力；如有，提出独立 auth/security design scope。
- 不复制、不硬编码、不逆向 replay 私有签名密钥或设备 secret。
- 不把 Skland community Web entry 扩展成后台 feed/account integration proof。
- 研究 CN/Bilibili/global/Endfield 差异；不要用 CN 森空岛证明 global 或 Bilibili 能力。

## Acceptance Criteria

- [ ] 研究报告列出 HoYo baseline 账号态功能和对应的 Hypergryph/Skland candidate endpoint/页面。
- [ ] 对每个 candidate 记录 endpoint、认证要求、签名/设备字段、响应语义、错误码和隐私风险。
- [ ] 明确区分 public Web navigation、anonymous config、signed frontend content、login-required account API。
- [ ] 给出每类能力的 Go / No-Go / 需另开安全设计结论。
- [ ] 如果有 Go/可设计能力，创建后续 Trellis task，包含明确用户授权、token storage/redaction、logout、failure behavior。
- [ ] 如果保持 No-Go，更新 `.pi/project/spec` 的 Skland/account gate。
- [ ] 研究过程不持久化、不日志输出真实 token、Cookie、authorization header、did、sign、device secret 或玩家隐私数据。

## No-Go / Out of Scope

- 本任务不实现战绩、实时便笺、签到、账号绑定、SelfQuery 或 Skland feed。
- 不复用 HoYo cookie/account model 作为 Skland implementation。
- 不把 Account Center gacha token 当作 Skland token。
- 不模拟官方客户端私有签名或设备指纹作为后台服务。

## Notes

- 相关规格：`.pi/project/spec/backend/hypergryph-launcher-content.md` 第 9 节 Skland Boundary；`.pi/project/spec/backend/arknights-gacha-account-center.md`。

## Completion Summary

- Created `research.md` with HoYo baseline mapping, Skland endpoint probe matrix, auth/signing/device boundary, privacy risk, CN/Bilibili/global/Endfield distinction, and per-capability decisions.
- Revalidated public Skland pages and anonymous `web/v1/game`; both remain Limited-Go only for navigation/config metadata.
- Revalidated feed/bulletin/recommendation, player binding/info, attendance, account info, and frontend token candidates; all remain No-Go for Starward backend account-state integration.
- Updated `.pi/project/spec/backend/hypergryph-launcher-content.md` with the 2026-05-28 account research gate.
- No follow-up implementation task was created because no safe minimal account-state capability was proven beyond already-documented public navigation/config.
