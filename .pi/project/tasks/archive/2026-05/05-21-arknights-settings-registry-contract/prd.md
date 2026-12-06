# 明日方舟 Windows 设置与注册表 contract 研究

## Goal

验证 Arknights PC 设置/注册表/config contract，禁止误用 HoYo Unity 注册表写入。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P2

## Requirements

- 收集真实 Windows 安装样本或官方/本地配置证据。
- 先做只读验证，记录 key/path/value/unit/default。
- 设计写入前必须有备份/回滚和 capability gate。
- 禁止通过 `GameBiz.GetGameRegistryKey()` fallback 到 `HKEY_CURRENT_USER` 写入。

## Acceptance Criteria

- [x] 研究文档给出明确可写/不可写结论。
- [x] 未验证前 `arknights_cn` 只保留基础 Starward 启动设置。

## Implementation Result - 2026-05-26

- 本地只读样本确认 `HKCU\Software\Hypergryph\Arknights` 存在 Unity `Screenmanager` 设置值，但同 key 也包含账号/cache/hot-update/local-state 类值。
- 当前结论：写入 No-Go。`arknights_cn` 仅保留 Starward 自有启动参数与弹窗窗口设置。
- 禁止将 Arknights 加入 `GameBiz.GetGameRegistryKey()` 后复用 HoYo `GameSettingService` 写入路径，也禁止写入 fallback `HKEY_CURRENT_USER`。
- 未来若启用写入，必须新增 Hypergryph 专用 settings provider、显式 allowlist、写前备份、失败回滚和独立 capability gate。

## Out of Scope

- 启用 HoYo 分辨率/语言/画质写入。
- 猜测注册表路径。
