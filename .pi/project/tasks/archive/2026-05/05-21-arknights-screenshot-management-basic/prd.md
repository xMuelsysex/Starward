# 明日方舟截图管理基础支持

## Goal

为 `arknights_cn` 启用基础截图管理：Starward 截图目录与用户外部目录。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P2

## Requirements

- 复核 `ScreenshotPage` 中所有 `CurrentGameId` / HoYoPlay config 依赖并为 GameBiz-only 游戏加 gate。
- 支持 Starward 自己截图目录，目录命名可基于 `Arknights.exe` / `GameBiz`。
- 支持用户手动添加外部截图目录。
- 不自动猜测 Arknights 游戏内截图目录。

## Acceptance Criteria

- [x] `arknights_cn` 可打开截图页面且不因 `CurrentGameId == null` 崩溃。
- [x] HoYo 游戏截图行为保持不变。
- [x] 删除/移动等文件操作沿用现有确认机制。

## Implementation Result - 2026-05-26

- `GameFeatureConfig.arknights_cn` 已启用 `ScreenshotPage`，仍不启用 `GameRecordPage` / `SelfQueryPage` 等账号态页面。
- `ScreenshotPage` / `ScreenshotPage2` 的 HoYoPlay config fallback 只在 `CurrentGameId is not null` 时执行；安装目录改用 `GameLauncherService.GetGameInstallPath(CurrentGameBiz)`。
- Arknights 的 Starward 截图目录来自 Hypergryph local identity `Arknights.exe`，即 `Screenshots/Arknights`；未添加游戏内截图目录猜测。
- `ScreenshotFolderManageDialog.CurrentGameId` 改为 nullable，备份失败日志不再解引用 null `CurrentGameId`。
- 验证：`dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` 通过，0 errors。

## Out of Scope

- 自动探测游戏内截图目录。
- 无确认删除用户图片。
