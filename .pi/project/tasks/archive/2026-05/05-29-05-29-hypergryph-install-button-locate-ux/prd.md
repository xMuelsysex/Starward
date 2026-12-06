# 鹰角未安装状态主按钮与定位链接 UX 对齐

## Goal

当指定鹰角游戏未检测到本地游戏时，启动页主按钮优先提供“安装游戏”，按钮下方显示小字“已安装？定位游戏”链接，样式参考用户提供截图。适用范围：

- `endfield_cn`
- `endfield_global`
- `endfield_bilibili`
- `arknights_bilibili`
- `arknights_global`

## User Requirement

- 未检测到游戏存在时，先提供安装游戏选项。
- 下面显示小字定位游戏，类似截图：主按钮文字“安装游戏”，下方“已安装？ 定位游戏”。
- 具体安装方式参考明日方舟国服已有任务/路径。
- 对终末地三个服务器、明日方舟 B 服和国际服都进行相应修改。

## Current Context

- `arknights_cn` 已有 Starward 内置包体安装能力。
- `arknights_bilibili` 已验证 package metadata/install，应该可走内置安装。
- `arknights_global` 没有 Starward 可执行 package provider，目前只有 public 官网/下载导航。
- `endfield_cn` / `endfield_global` 有官方 launcher 下载入口和 `Endfield.exe` local identity，但没有 Starward package metadata。
- `endfield_bilibili` 没有 Bilibili Endfield PC package/local identity，不能猜测 exe 或安装包。
- 当前 Hypergryph provider No-Go 边界仍必须保留：不复用 HoYoPlay `GameId`、不启用未验证 package/feed/account/repair/predownload/hardlink。

## Requirements

- 调整启动页未安装状态，使目标 GameBiz 主按钮显示安装动作，按钮下方显示定位游戏小字链接。
- 对有 Starward package capability 的目标（当前 `arknights_bilibili`）点击安装应走内置安装对话框。
- 对无 Starward package capability 但有 public 官方下载入口的目标（`arknights_global`、`endfield_cn`、`endfield_global`）点击安装应打开已验证的官方下载/商店/官方 launcher 下载外部链接。
- 对无 Starward package capability 且无 public 下载入口的目标（当前 `endfield_bilibili`）点击安装不应猜测下载地址；应给出未验证/不支持提示，并保留定位/自定义启动路径。
- “定位游戏”链接必须调用现有 locate/configure flow，不进入 provider package execution。
- 不影响 HoYoPlay 游戏现有安装/定位/预下载/启动行为。
- 不影响 `arknights_cn` 已有内置安装行为。
- 保持 DailyNote/Auth/Cloud 等 HoYo-only 控件对 Hypergryph 的隐藏边界。

## Acceptance Criteria

- [ ] `arknights_bilibili` 未安装时主按钮为安装游戏，下方显示定位游戏；点击主按钮走内置安装。
- [ ] `arknights_global` 未安装时主按钮为安装游戏，下方显示定位游戏；点击主按钮打开官方下载/商店 public URL，不进入 Starward package RPC。
- [ ] `endfield_cn` / `endfield_global` 未安装时主按钮为安装游戏，下方显示定位游戏；点击主按钮打开官方 launcher download public URL，不进入 Starward package RPC。
- [ ] `endfield_bilibili` 未安装时主按钮为安装游戏，下方显示定位游戏；点击主按钮不猜测安装源，显示明确 unsupported/provider-not-verified guidance。
- [ ] 目标 GameBiz 的定位链接可见并能调用 locate/configure flow。
- [ ] 未验证 GameBiz 仍不能进入 package metadata/install/update execution path。
- [ ] HoYoPlay 游戏行为不回归。
- [ ] 构建通过。

## No-Go / Out of Scope

- 不新增 Endfield/Global Starward package provider。
- 不抓取官网/launcher installer 转为内置包体安装。
- 不为 `endfield_bilibili` 猜测 exe、下载 URL、registry key 或 package endpoint。
- 不启用 repair、predownload、hardlink、cloud game、daily note、account、SelfQuery、Skland backend account/feed。
- 不提交 git commit。
