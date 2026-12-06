# 鹰角已验证包体渠道安装对齐

## Goal

让已验证的鹰角包体渠道（当前重点：`arknights_cn` 与 `arknights_bilibili`）在启动器安装、更新、包体展示、任务恢复和错误提示体验上尽量向 HoYoPlay 可执行包体体验对齐，同时严格保留未验证能力的 No-Go gate。

## HoYo Baseline

- HoYoPlay 游戏通过 `GameId` 获取 config/package/branch/Sophon 元数据。
- 启动器支持安装、更新、恢复下载、包体设置页、安装任务进度、卸载/定位、音频包、部分游戏硬链接、修复、预下载等。
- 执行路径会在安装/更新前使用 provider 元数据生成任务，并由 RPC 下载/校验/解压。

## Hypergryph Current Status

- `HypergryphGameRegistry` 当前标记：
  - `arknights_cn`: `PackageMetadata=true`, `PackageInstall=true`, `LauncherFeed=true`, `AnnouncementWindow=true`。
  - `arknights_bilibili`: `PackageMetadata=true`, `PackageInstall=true`, `AnnouncementWindow=true`, `LauncherFeed=false`。
  - global Arknights / Endfield provider package capabilities false。
- `GameLauncherService.CanCheckGamePackage/CanInstallGamePackage` 已走 Hypergryph capability gate。
- `GameLauncherPage` 已有 `CurrentGameId is null` 的 Hypergryph install/update/start 分支。
- `external-package-providers.md` 要求 install/update execution 必须使用 live official metadata，校验每个 split pack size/md5，不得用 stale display cache 执行。
- Repair、predownload、hardlink 对 Hypergryph 仍 No-Go。

## Requirements

- 审查并补齐 `arknights_cn` 与 `arknights_bilibili` 的 install/update/package-page UX，使其与 HoYoPlay 已有体验在可验证范围内一致。
- 确保 `arknights_bilibili` 以其独立 verified `channel=2/sub_channel=2` identity 执行，不继承 CN feed/repair/predownload/red-dot。
- 包体页可以显示已验证 metadata；执行 install/update 必须重新获取最新官方 metadata，而不是使用 display cache。
- UI 中不应展示 Hypergryph 不支持的 repair、predownload、hardlink、audio-package 入口。
- 未验证 GameBiz（`arknights_global`、Endfield 系列）不得进入 package metadata/install/update execution path。
- 错误提示应明确 provider 能力未验证，而不是表现为 HoYoPlay config null 或崩溃。
- HoYoPlay 安装/更新/修复/预下载/硬链接逻辑不得回归。

## Acceptance Criteria

- [ ] `arknights_cn` 和 `arknights_bilibili` 可见并可执行的包体能力只包含已验证 install/update/package-view 范围。
- [ ] `arknights_bilibili` install/update 请求使用 `channel=2`、`sub_channel=2`，不复用 CN identity。
- [ ] 未验证 Hypergryph GameBiz 不显示或不能进入 package install/update execution。
- [ ] Hypergryph execution path 在创建任务前重新获取 official metadata。
- [ ] Hypergryph split pack URL、size、MD5 校验要求与规格一致；缺失字段阻止任务创建。
- [ ] Hypergryph repair、predownload、hardlink UI/命令保持禁用。
- [ ] HoYoPlay package/install/update/repair/predownload 行为不回归。
- [ ] `./build.ps1` 通过；必要时补充 focused review/测试记录。

## No-Go / Out of Scope

- 不研究或启用 Hypergryph repair/predownload/hardlink；这些由 `05-28-hypergryph-repair-predownload-research` 先行。
- 不启用 global Arknights 或 Endfield package install，除非另有官方 Windows package metadata contract。
- 不抓取官网/launcher installer URL 作为 Starward package execution metadata。
- 不发送 token、Cookie、真实 device id、device secret 或私有签名。

## Notes

- 相关规格：`.pi/project/spec/backend/external-package-providers.md` 中 Hypergryph latest package metadata、non-CN/channel matrix、repair/predownload/hardlink gate。

## Implementation Summary

- Hardened `HypergryphClient.GetLatestGameAsync(...)` with provider metadata validation before package display or executable task conversion:
  - non-empty version
  - non-null package/packs
  - positive total size
  - absolute HTTP(S) split-pack URLs
  - positive split-pack sizes
  - 32-hex-character split-pack MD5
- Kept `arknights_cn` and `arknights_bilibili` as the only Hypergryph package metadata/install channels; `arknights_bilibili` remains independently configured with `channel=2` and `sub_channel=2`.
- Preserved RPC execution refetch behavior: `GamePackageService.PrepareHypergryphGamePackageAsync(...)` calls `_hypergryphClient.GetLatestGameAsync(...)` immediately before creating `TaskFiles`, so display cache is not execution metadata.
- Improved install dialog unsupported/error UX for GameBiz-only Hypergryph entries by surfacing the provider-not-verified message instead of hiding as a null HoYoPlay config path.
- Hid the package-page predownload pivot for Hypergryph package metadata pages; HoYoPlay package page/pre-download behavior remains unchanged.
- Updated unsupported-channel localization to say the official Hypergryph package provider has not been verified for Starward built-in install/update.
- Updated `.pi/project/spec/backend/external-package-providers.md` to document Bilibili package scope, split-pack validation, visual-assets capability in the capability model, and provider-not-verified UX.

## Validation

- Live metadata probe verified both supported channels return valid current package metadata:
  - `arknights_cn`: `channel=1`, `sub_channel=1`, `version=73.0.0`, `packs=19`, all sampled fields valid.
  - `arknights_bilibili`: `channel=2`, `sub_channel=2`, `version=73.0.0`, `packs=19`, first MD5 `6fe6b1d9ebcd728c69c13735b39ba93b`, all sampled fields valid.
- Static gate checks passed:
  - `arknights_bilibili` registry identity contains `Channel = 2` and `SubChannel = 2`.
  - No Hypergryph registry descriptor enables `Repair = true` or `Predownload = true`.
  - Bilibili descriptor does not enable `LauncherFeed`.
  - RPC path refetches latest metadata before assigning Hypergryph `TaskFiles`.
  - Hypergryph package page sets `IsPreInstallPackageVisible = false`.
- `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal` passed after Trellis check fix with existing unrelated warnings and `0` errors.
- `powershell.exe -NoProfile -ExecutionPolicy Bypass -File "./build.ps1"` passed; final launcher build reported `已成功生成`, `0` warnings, `0` errors for the native launcher step. Managed publish emitted existing trim warnings only.
- `git diff --check` on touched source/spec files passed with only existing LF/CRLF warnings.
- `trellis-check` sub-agent reviewed the task and found no remaining blockers; it fixed the Hypergryph predownload package-page pivot visibility issue.
