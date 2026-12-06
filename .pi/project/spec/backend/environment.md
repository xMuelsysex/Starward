# Environment and App Configuration

> Starward environment guidance covers Windows desktop startup, portable/removable storage behavior, registry/config-file loading, cache paths, and WebView2 data folders.

## Actual Scope

Starward is a Windows WinUI/.NET application. Environment behavior is implemented through `AppConfig` and related startup code, not through Electron app paths or JavaScript process setup.

Use this guide when changing:

- Application data or cache folders.
- Portable/removable storage behavior.
- `config.ini` or registry loading.
- WebView2 user data folder setup.
- Startup-time environment variables.

## Local Command Shell

- 本仓库的本地命令统一使用 Windows 原生 PowerShell，直接调用 Windows 工具链和 Git。
- 主人于 2026-07-16 明确要求停止使用 WSL；后续命令、路径和脚本执行沿用原生 PowerShell 环境。

## Temporary Desktop Validation Candidate

- 当前源码、构建包和实际运行进程的绑定规则统一见根 [AGENTS.md「构建与运行候选绑定」](../../../../AGENTS.md#构建与运行候选绑定)。旧候选证据沿用原始源码范围，构建与桌面结果分别记录。
- 适用范围：主人已授权桌面验证，且标准 SDK/工具链缺失，需要准备本地临时 Debug 候选。正式构建/打包继续遵循 `global.json` 与 `build.ps1`。
- 2026-10-28 的已验证案例：本机缺少锁定 SDK `10.0.203` 及 Windows SDK 注册表路径；使用已安装 SDK `10.0.301` 的 `MSBuild.dll`，完成本地缓存离线恢复后，显式传入 `CsWinRTWindowsMetadata` 的缓存 `winmd` 目录，UI/XAML 编译成功并启动。命令、警告与限制见 [桌面验证报告](../../tasks/2026-10-28-orca-desktop-validation/report.md#编译准备与检查)。
- 此路径是带日期的临时编译案例；项目 SDK、注册表和构建文件保持原样。它的证据范围为该 Debug 候选的桌面执行，完整打包与 Release/修剪结果另行验证。
- 数据隔离沿用现有便携模式：测试根目录的 `version.ini` 用于便携识别，`config.ini` 的 `UserDataFolder` 指向独立空目录，子目录保存应用文件。真实数据库保持原位；程序版本显示值与源码提交分别记录。
- 固定磁盘便携模式的缓存、WebView2 和日志仍位于 `%LocalAppData%/Starward`。独立数据库仅隔离数据库与测试偏好；缓存共享和页面自动网络请求须在报告中注明。依据：`AppConfig.Configuration.cs` 的便携路径与缓存初始化流程。

## Local Release Toolchain Evidence

- 完整构建沿用 `global.json` 锁定的 SDK 和 `build.ps1`。缺少锁定 SDK 时，先报告实际版本及恢复失败原因；独立下载工具链、修改系统安装和更改项目 SDK 分别确认。临时 Debug 编译案例按其日期及产物范围使用。
- 自包含 Release/ReadyToRun 依赖对应运行时与 Crossgen2 缓存；切换 SDK 会改变默认运行时依赖。2026-10-29 的 SDK 10.0.301 离线发布请求 10.0.9 Crossgen2，恢复到锁定 10.0.203 后使用 10.0.7；x64 单目标包装参数仅用于该次本地构建，项目声明保持原样。
- .NET 发布、原生 Launcher、便携归档分别核对。主程序发布成功证明该阶段完成；完整交付需要根启动器、version.ini 和归档证据。MSB8020 按实际工具集、平台 targets、头文件和库取证，安装目录或编译器二进制的存在仅覆盖其本身。
- Windows SDK 路径读取 Windows Kits `Installed Roots` / Microsoft SDKs 的注册表值，再检查对应版本的 Include、Lib 和 bin；本地可安装到自定义磁盘。2026-10-29 安装后的实际根目录为 `D:/Windows Kits/10/`；默认 `Program Files (x86)` 路径观察只覆盖该目录。VS Installer 退出码、组件落盘和后续构建结果分别记录，安装成功后仍以实际构建结果确认工具链可用。
- 2026-10-29 案例：锁定 SDK 已独立恢复，主程序 x64 Release 发布与两份根参数复制核对完成；首次 Launcher 构建因本机 v145 targets/头文件/库缺失失败。获准定向补齐 v14.51 与 Windows SDK 26100 后，完整 `build.ps1` 返回 0，便携 ZIP 已生成，清单及参数副本静态核对通过；应用运行保持未验。命令、退出码及产物证据见 [重新打包任务](../../../tasks/2026-10-29-release-repackage/task.md)。

## HoYoShade Deployment Connectivity

- 主人于2026-10-29明确更新部署约定：HoYoShade完整迁移目标的部署环境允许联网，支持版本/组件清单查询、下载、更新及应用级网络功能。
- 开发期编译继续使用现有缓存离线恢复。实现联网能力与实际安装、执行第三方程序、修改系统时间/权限/网络策略分别授权；根参数文件保存端点与重要参数。
- 实施状态由 [完整迁移任务](../../tasks/2026-10-29-hoyoshade-full-parity/task.md) 记录，历史离线交付记录保持历史语义。

## Configuration Sources

Starward supports multiple configuration sources. Preserve the existing precedence and fallback behavior unless the task explicitly changes it.

Important concepts include:

- Install type detection.
- Portable mode.
- Removable storage mode.
- Local config file loading.
- Registry loading.
- Cache folder resolution.

## Initialization Order

Path and environment setup must happen before dependent components initialize.

Check ordering when touching:

- `AppConfig` initialization.
- WebView2 user data folder environment variable.
- database/cache/log path resolution.
- portable/removable storage detection.
- services that read config in constructors or static initializers.

If a value is consumed during startup, update it in the startup path before the consumer is created. Runtime changes need an explicit refresh/reload path or a documented restart requirement.

## Portable and Removable Storage

When changing path logic:

- Check both installed and portable scenarios.
- Check removable storage behavior.
- Keep paths deterministic and writable.
- Avoid assuming the executable directory is always writable.
- Preserve compatibility with existing `config.ini` behavior.

## WebView2 Data Folder

Starward sets the `WEBVIEW2_USER_DATA_FOLDER` process environment variable for WebView2 data isolation.

When touching this behavior:

- Set it early enough for WebView2 initialization.
- Keep the folder under the resolved app/cache data location.
- Avoid sharing unintended state between portable and installed modes.

Wrong:

```csharp
// Creating WebView2/page first, then changing WEBVIEW2_USER_DATA_FOLDER later.
```

Correct:

```csharp
// Resolve app/cache data paths first, set WEBVIEW2_USER_DATA_FOLDER, then create WebView2 views.
```

## Fallback Behavior

Some configuration paths intentionally catch non-critical failures and fall back to defaults. Do not replace these with hard failures unless the existing behavior is clearly wrong for the task.

If changing fallback logic:

- Identify the user-visible effect.
- Add logging when diagnostics are valuable.
- Preserve app startup resilience for optional configuration sources.

## Scenario: Hypergryph Official Game Settings Registry

### 1. Scope / Trigger

- Trigger: enabling game settings for Hypergryph PC games in `GameSettingPage` / `GameSettingService`.
- This contract covers only verified official CN clients until each extra channel is independently probed.

### 2. Signatures

```csharp
public static bool IsResolutionSettingSupported(GameBiz biz);
public static GraphicsSettings_PCResolution_h431323223? GetGameResolutionSetting(GameBiz biz);
public static void SetGameResolutionSetting(GameBiz biz, GraphicsSettings_PCResolution_h431323223 model);
public static bool IsHypergryphFpsSettingSupported(GameBiz biz);
public static int GetHypergryphFPSIndex(GameBiz biz);
public static void SetHypergryphFPSIndex(GameBiz biz, int fpsIndex);
```

Verified registry roots:

```text
arknights_cn -> HKEY_CURRENT_USER\Software\Hypergryph\Arknights
endfield_cn  -> HKEY_CURRENT_USER\Software\Hypergryph\Endfield
```

Verified value names:

```text
Screenmanager Resolution Width_h182942802       REG_DWORD
Screenmanager Resolution Height_h2627697771     REG_DWORD
Screenmanager Fullscreen mode_h3630240806       REG_DWORD; 1 = fullscreen/borderless, 3 = windowed
Screenmanager Resolution Use Native_h1405027254 REG_DWORD
common_setting_h2012961537                      REG_BINARY containing UTF-8 JSON (Arknights)
video_full_screen_h1998742411                   REG_DWORD (Endfield)
video_resolution_h1805082501                    REG_DWORD (Endfield)
video_resolution_width_h583690364               REG_DWORD (Endfield)
video_resolution_height_h2517654917             REG_DWORD (Endfield)
video_frame_rate_8_h697513772                   REG_DWORD (Endfield; 30=3000, 60=2000, 120=1000)
```

### 3. Contracts

- `GameSettingPage` must ask `GameSettingService.IsResolutionSettingSupported(CurrentGameBiz)` instead of duplicating provider/channel checks in UI code.
- Hypergryph support is gated by exact `GameBiz.Value`: `GameBiz.arknights_cn` and `GameBiz.endfield_cn` only.
- Bilibili and global Hypergryph channels must stay disabled until their registry/product paths are verified separately.
- Arknights read flow should prefer Unity `Screenmanager` width/height/fullscreen keys and may fall back to `common_setting_h2012961537.resolutionSetting` when width/height are absent.
- Endfield read flow should prefer verified `video_*` width/height/fullscreen keys and fall back to Unity `Screenmanager` keys when `video_*` dimensions are absent.
- Resolution write flow must update Unity `Screenmanager` keys for both games; additionally update Arknights `common_setting_h2012961537.resolutionSetting` or Endfield `video_*` resolution keys.
- FPS write flow must preserve mappings: Arknights `fpsStrategy` 30=0, 60=1, 120=2; Endfield `video_frame_rate_8_h697513772` 30=3000, 60=2000, 120=1000.
- Do not read or write SDK/login/cache/UID values such as `u8sdk_cached_uid`, `HGSDKV2_USERNAME`, `PLDK_cachedUserId`, `sdk_data_*`, or `ClientData/User/<uid>` for settings UI.

### 4. Validation & Error Matrix

| Condition | Behavior |
| --- | --- |
| `biz` is `arknights_cn` or `endfield_cn` | Use the dedicated Hypergryph registry root before any HoYo registry lookup |
| `biz` is Hypergryph Bilibili/global | `IsResolutionSettingSupported` returns false for the Hypergryph path |
| Arknights Unity width/height are positive | Return those dimensions with fullscreen derived from `Screenmanager Fullscreen mode_h3630240806 != 3` |
| Arknights Unity dimensions are missing but `common_setting.resolutionSetting` has positive width/height | Return the JSON dimensions |
| Endfield `video_*` width/height are positive | Return those dimensions with fullscreen derived from `video_full_screen_h1998742411 != 0` |
| Endfield `video_*` dimensions are missing | Fall back to Unity Screenmanager dimensions/fullscreen |
| Arknights `common_setting_h2012961537` is absent on write | Create the minimal default JSON object and then set `resolutionSetting` / `fpsStrategy` |
| Arknights `common_setting_h2012961537` is malformed or not a JSON object | Throw a JSON error so the page can surface/log failure instead of claiming success |

### 5. Good/Base/Bad Cases

- Good: `arknights_cn` writes `HKCU\Software\Hypergryph\Arknights` and preserves unrelated `common_setting` fields such as volume, graphics flags, and cursor size.
- Good: `arknights_cn` maps FPS 30/60/120 to `common_setting_h2012961537.fpsStrategy` 0/1/2.
- Good: `endfield_cn` writes `HKCU\Software\Hypergryph\Endfield` `video_*` settings without touching `ClientData/User/<uid>` JSON files.
- Good: `endfield_cn` maps FPS 30/60/120 to `video_frame_rate_8_h697513772` 3000/2000/1000.
- Base: HoYo games continue to use `GameBiz.GetGameRegistryKey()` and existing HoYo-specific registry keys.
- Bad: enabling `arknights_bilibili` by checking `biz.Game is GameBiz.arknights`; channel identity matters for unverified registry contracts.
- Bad: replacing the whole `common_setting_h2012961537` JSON with only `resolutionSetting`, because that discards in-game volume/graphics settings.

### 6. Tests Required

- Contract test that `GameSettingPage` delegates resolution support to `GameSettingService`.
- Contract test that Hypergryph support gate contains `arknights_cn` and `endfield_cn` only, and does not contain `bilibili`.
- Contract test that official registry roots are present and provider routing happens before HoYo registry key resolution.
- Contract test that FPS UI is service-gated and Arknights/Endfield FPS mappings stay fixed.
- Contract test that Endfield writes use the verified `video_frame_rate_8_h697513772` key.
- Compile check for `src/Starward/Starward.csproj` after changing registry/service code.

### 7. Wrong vs Correct

#### Wrong

```csharp
IsResolutionSettingEnable = CurrentGameBiz.Game is GameBiz.arknights or GameBiz.endfield;
```

#### Correct

```csharp
IsResolutionSettingEnable = GameSettingService.IsResolutionSettingSupported(CurrentGameBiz);
```

## Dev/Installed/Portable Isolation

External desktop templates often separate development and production data. In Starward, the equivalent question is whether a path belongs to installed, portable, or removable-storage mode.

Before adding or changing a path:

- [ ] Identify which install modes use it.
- [ ] Verify it does not accidentally share cache/state across modes.
- [ ] Verify the location is writable.
- [ ] Keep existing `config.ini` and registry precedence unless intentionally changing semantics.

## Scenario: Local Build Output Runtime Data Cleanup

### 1. Scope / Trigger

- Trigger: code changes local build scripts such as `build.ps1`, portable build output layout, or runtime files under repository `build/`.
- This scenario is about preventing local portable build outputs from carrying user runtime/account data into future artifacts.
- It does not authorize deleting existing user data outside the controlled build-output cleanup boundary.

### 2. Signatures

Current local build script boundary:

```powershell
param(
    [string] $Architecture = "x64",
    [string] $Version = "1.0.0",
    [string] $Output = "build/Starward"
)
```

Cleanup helper shape:

```powershell
Clear-StarwardRuntimeData -OutputRoot $OutputFullPath
```

Known runtime/privacy entries under a portable output root:

```text
config.ini
StarwardDatabase.db
StarwardDatabase.db-wal
StarwardDatabase.db-shm
.cache/
DatabaseBackup/
Screenshots/
```

### 3. Contracts

- Local build cleanup may remove only known runtime/privacy files and directories from the selected output root; do not delete the whole output directory.
- Cleanup must be constrained to paths under the repository `build/` directory.
- If `-Output` resolves outside repository `build/`, the script must warn and skip runtime cleanup rather than trying to clean the external path.
- Clean the entire `.cache` directory; do not preserve sub-caches such as WebView, logs, thumbnails, backgrounds, or update caches in local build output.
- This local build-script cleanup is separate from `publish.cs` or CI release pipelines unless those pipelines are explicitly changed and specified.

### 4. Validation & Error Matrix

| Condition | Behavior |
| --- | --- |
| `$Output` is under repository `build/` | Delete only the listed runtime/privacy entries if present |
| `$Output` is outside repository `build/` | Print warning and skip cleanup |
| Listed runtime entry does not exist | Ignore without failing the build |
| `build.ps1` parses incorrectly | Fail validation before shipping script changes |
| A change proposes deleting the entire output directory | Reject unless a separate task/spec explicitly authorizes it |

### 5. Good/Base/Bad Cases

- Good: rebuilding `build/Starward` removes stale `StarwardDatabase.db`, `config.ini`, `.cache`, backups, and screenshots before publishing new app files into that output root.
- Base: a developer passes `-Output D:\Temp\Starward`; cleanup warns and skips privacy cleanup because the path is outside repository `build/`.
- Bad: `Remove-Item $Output -Recurse` in `build.ps1`, because it can delete non-runtime build artifacts and is unsafe if output path resolution is wrong.
- Bad: cleaning an external `-Output` path just because it contains Starward-looking files.

### 6. Tests Required

- PowerShell parse check for `build.ps1`.
- `git diff --check` after script edits.
- Static review that path guard compares fully resolved paths and cleanup targets only known runtime entries.
- Avoid destructive external-path simulation unless the user explicitly approves it.

### 7. Wrong vs Correct

#### Wrong

```powershell
# Too broad and unsafe for path mistakes.
Remove-Item $Output -Recurse -Force
```

#### Correct

```powershell
$OutputFullPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
Clear-StarwardRuntimeData -OutputRoot $OutputFullPath
```

## Quick Reference

| Concern | Starward Reality |
| --- | --- |
| App config entry point | `AppConfig` |
| Portable config | `config.ini` near portable installation paths |
| Windows integration | Registry and app instance behavior |
| Web runtime data | WebView2 user data folder |
| JavaScript/Electron userData | Obsolete template residue |

## Real Reference Files

- `src/Starward/AppConfig.Configuration.cs`
- `src/Starward/App.xaml.cs`
