# 鹰角本地启动页体验对齐

## Goal

对齐 HoYoPlay 启动页的非账号/非 provider 本地体验，检查并补齐鹰角 GameBiz-only 路径中的启动器侧栏、官网/下载/社区入口、本地启动/自定义启动、启动状态、设置、截图、空状态提示和 unsupported messaging 的一致性。

## HoYo Baseline

- HoYoPlay 启动页基于 `CurrentGameId` 显示云游戏、官网/公告/每日便笺/通行证授权登录等侧栏能力，并提供启动、定位、设置、截图、播放时间、背景等基础体验。
- 对已安装游戏，HoYoPlay path 能识别 exe、进程、版本、安装路径和启动状态。

## Hypergryph Current Status

- 鹰角 GameBiz 没有 HoYoPlay `GameId`，本地路径依赖 `GameBiz`、`HypergryphGameRegistry.LocalIdentity` 与 custom launch 设置。
- 当前代码已有：
  - public official website/download/Skland community side buttons；
  - `AnnouncementWindow` standalone side entry；
  - GameBiz-based install/start/update branches；
  - `CanDirectLaunchGame` / `ShouldConfigureCustomLaunch`；
  - selector icons/thumbnails and server text badges；
  - static Endfield/Arknights visual assets in working tree/spec。
- HoYo-only sidebar controls (`DailyNoteButton`, `GameAuthLoginButton`) are hidden when `CurrentGameId is null`，这符合当前安全边界。
- 部分未验证 Hypergryph entries 只能 local locate/custom-launch，不能 package/feed/account。

## Requirements

- 审查鹰角所有 GameBiz 的启动页入口和状态：`arknights_cn`、`arknights_bilibili`、`arknights_global`、`endfield_cn`、`endfield_global`、`endfield_bilibili`。
- 官网、官方下载、森空岛、公告入口只按已验证 mapping 显示；外部导航只允许 public `http/https`。
- 本地启动路径应优先使用 verified `LocalIdentity.ExecutableName`；无 local identity 的 GameBiz 使用 custom launch/configure flow，不猜测 exe。
- 不支持 package management 的 GameBiz 应显示清晰 unsupported/locate/configure guidance，而不是误导用户安装或失败。
- Play time、process detection、screenshot backup、settings page 对 GameBiz-only path 应保持可用或有明确禁用状态。
- HoYo-only daily note/auth login/cloud controls 对 Hypergryph 保持隐藏，除非另有账号/provider contract。
- 保持 UI 简洁：不要新增重复入口；已有 feed 右侧公告入口与 standalone sidebar 公告入口应语义清楚。

## Acceptance Criteria

- [ ] 六个 Hypergryph GameBiz 的 launcher visible controls 与 capability matrix 一致。
- [ ] public website/download/Skland/community/announcement links 的显示条件与 spec mapping 一致。
- [ ] `endfield_cn` / `endfield_global` 使用 `Endfield.exe` local identity 时能走 local direct launch/process tracking；`endfield_bilibili` 不猜测本地 identity。
- [ ] 无 package capability 的 GameBiz 不进入 install/update package execution path。
- [ ] 无 local identity 且无 package capability 的 GameBiz 显示 custom-launch/configure 或 locate guidance，而不是 crash。
- [ ] HoYo-only controls 对 `CurrentGameId is null` Hypergryph games 不显示、不调用 HoYo APIs。
- [ ] Screenshot/settings/playtime GameBiz-only path 有 focused manual/test review 记录。
- [ ] `./build.ps1` 通过。

## No-Go / Out of Scope

- 不实现 package provider、repair、predownload、hardlink、cloud game、daily note、game record、SelfQuery 或 Skland account APIs。
- 不把官网/下载/社区 URL 当作 provider capability proof。
- 不为未验证 GameBiz 猜测 exe、registry key、screenshot directory 或 package endpoint。
- 不复制 HoYoPlay `GameId` 或 HoYo account/notice/cloud APIs。

## Notes

- 本任务偏 UI/UX polish 和 capability regression check；若审查发现 provider/account 缺口，应链接到对应研究/实现任务而不是内联扩大范围。

## Implementation / Review Summary

- Reviewed all six Hypergryph GameBiz launcher paths against the capability matrix:
  - `arknights_cn`: package/install/update, launcher feed, visual assets, announcement window, local `Arknights.exe`.
  - `arknights_bilibili`: package/install/update, announcement window, local `Arknights.exe`; no launcher feed/red-dot/repair/predownload.
  - `arknights_global`: no provider/local executable identity; uses custom-launch/configure guidance only.
  - `endfield_cn` / `endfield_global`: local `Endfield.exe` identity for direct launch/process tracking; no provider package/feed/account capabilities.
  - `endfield_bilibili`: no provider/local executable identity; uses custom-launch/configure guidance only.
- Confirmed side-bar link mappings are public `https` entries only:
  - official websites, official download/store/launcher entries, Skland community pages, and standalone announcement entries follow the spec mapping.
- Confirmed package install/update/resume/uninstall gates remain guarded by `GameLauncherService.CanInstallGamePackage(...)` and service/RPC gates; unverified GameBiz do not enter package execution.
- Confirmed HoYo-only controls stay hidden/no-op for `CurrentGameId is null` Hypergryph pages:
  - daily note and auth login bind visibility to `CurrentGameId`.
  - cloud game is initialized collapsed and only shown by HoYo feature config.
- Confirmed playtime and process detection use GameBiz paths, verified executable names where available, and custom launch only when explicitly configured.
- Confirmed settings page and custom launch flow work for GameBiz-only paths without requiring HoYoPlay `GameId`.
- Fixed runtime screenshot capture folder naming so GameBiz-only Hypergryph screenshots use a verified executable-derived folder name or `GameBiz.Value`, not a custom launcher helper process name.
- Updated `.pi/project/spec/backend/external-package-providers.md` with the runtime screenshot-folder rule.

## Validation

- Focused static matrix check passed for registry capabilities/local identities, link mappings, HoYo-only controls, screenshot fallback, and custom-launch/local-launch behavior.
- `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed with existing unrelated warnings and `0` errors.
- `powershell.exe -NoProfile -ExecutionPolicy Bypass -File "./build.ps1"` passed; final native launcher step reported `已成功生成`, `0` warnings, `0` errors. Managed publish emitted existing trim warnings only.
- `git diff --check` on touched launcher/screenshot/registry files passed with only existing LF/CRLF warnings.
- `trellis-check` sub-agent reviewed the current worktree and found no remaining blockers.
