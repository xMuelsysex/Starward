# Design: 鹰角官服游戏设置

## 影响层

- UI/XAML：复用现有 `GameSettingPage` 分辨率 UI；不新增大块布局。
- UI 状态：扩展 `IsResolutionSettingEnable` 的游戏判断；应用按钮沿用现有状态。
- 服务：扩展 `GameSettingService`，集中处理鹰角注册表路径、JSON 模型、读写。
- 配置/Windows：读取和写入 `HKCU\Software\Hypergryph\Arknights|Endfield`。
- 数据库/RPC：不涉及。

## 数据流

### 读取

```text
GameSettingPage.OnLoaded
 -> InitializeGameSettingAsync
 -> GameSettingService.GetGameResolutionSetting(CurrentGameBiz)
 -> Registry HKCU\Software\Hypergryph\...
 -> GraphicsSettings_PCResolution_h431323223
 -> UI state / XAML
```

### 写入

```text
用户修改分辨率/全屏
 -> ApplySettingCommand
 -> GameSettingService.SetGameResolutionSetting(CurrentGameBiz, model)
 -> Registry Unity Screenmanager keys
 -> Arknights: Registry common_setting_h2012961537 JSON
 -> Endfield: Registry video_* resolution keys

用户修改鹰角帧率
 -> ApplySettingCommand
 -> GameSettingService.SetHypergryphFPSIndex(CurrentGameBiz, index)
 -> Arknights: Registry common_setting_h2012961537.fpsStrategy
 -> Endfield: Registry video_frame_rate_8_h697513772
```

## 注册表契约

官服路径：

| GameBiz | Registry key |
| --- | --- |
| `arknights_cn` | `HKEY_CURRENT_USER\Software\Hypergryph\Arknights` |
| `endfield_cn` | `HKEY_CURRENT_USER\Software\Hypergryph\Endfield` |

Unity 基础键：

| Key | Type | Meaning |
| --- | --- | --- |
| `Screenmanager Resolution Width_h182942802` | REG_DWORD | 当前宽度 |
| `Screenmanager Resolution Height_h2627697771` | REG_DWORD | 当前高度 |
| `Screenmanager Fullscreen mode_h3630240806` | REG_DWORD | 1 = fullscreen/borderless, 3 = windowed（按 Unity 现有项目模式） |
| `Screenmanager Resolution Use Native_h1405027254` | REG_DWORD | 是否使用原生分辨率 |

明日方舟综合设置键：

- `common_setting_h2012961537`
- 类型：REG_BINARY，内容是 UTF-8 JSON 字符串（通常无 NUL 或可容忍尾部 NUL）
- 关键字段：
  - `resolutionSetting.width`
  - `resolutionSetting.height`
  - `resolutionSetting.isFullScreen`
  - `resolutionSetting.isBorderless`
  - `fpsStrategy`：30 -> 0, 60 -> 1, 120 -> 2

终末地视频设置键：

| Key | Type | Meaning |
| --- | --- | --- |
| `video_full_screen_h1998742411` | REG_DWORD | 1 = fullscreen, 0 = windowed |
| `video_resolution_h1805082501` | REG_DWORD | resolution mode marker |
| `video_resolution_width_h583690364` | REG_DWORD | 当前宽度 |
| `video_resolution_height_h2517654917` | REG_DWORD | 当前高度 |
| `video_frame_rate_8_h697513772` | REG_DWORD | FPS 档位：30 -> 3000, 60 -> 2000, 120 -> 1000 |

## 兼容策略

- 仅 `arknights_cn` / `endfield_cn` 返回鹰角注册表路径；B 服返回不支持，避免误写。
- 明日方舟读取分辨率优先使用 Unity Screenmanager 键；若宽高缺失，尝试 `common_setting.resolutionSetting`。
- 终末地读取分辨率优先使用 `video_*` 键；若宽高缺失，再尝试 Unity Screenmanager 键。
- 写入时同步更新 Unity Screenmanager 键；明日方舟额外更新 `common_setting.resolutionSetting`，终末地额外更新 `video_*` 分辨率键，减少游戏读取不同来源导致的不一致。
- 明日方舟 `common_setting` 不存在时创建包含默认字段的最小 JSON；存在时只改相关字段，保留未知字段。
- JSON 格式损坏时抛出 `JsonException`，由页面已有 try/catch 展示错误并记录日志，不伪造成功。

## UI 策略

本次复用现有分辨率 UI，并在右侧图形设置区域新增鹰角专用 FPS 下拉框。音量与其它图形读写可作为后续 UI 扩展，但本次不增加未被调用的服务接口。

## 风险

- 鹰角游戏的全屏模式枚举需要真机确认；暂按当前 Unity/绝区零逻辑：`1` 表示全屏，`3` 表示窗口。
- 官服和 B 服可能共用产品名，但本次明确只写官服路径；B 服后续需单独验证路径。
