# PRD: 实现鹰角官服游戏设置

## 背景

Starward 的 `GameSettingPage` 已对明日方舟和终末地展示设置入口，但 `GameSettingService` 目前只对米哈游游戏实现分辨率、语音、图形等注册表读写。经本机只读探测，鹰角 PC 客户端将主要游戏设置写入 Windows Unity PlayerPrefs 注册表：

- 明日方舟官服：`HKCU\Software\Hypergryph\Arknights`
- 终末地官服：`HKCU\Software\Hypergryph\Endfield`

## 范围

本次只实现官服：

- `GameBiz.arknights_cn`
- `GameBiz.endfield_cn`

暂不实现：

- `arknights_bilibili`
- `endfield_bilibili`
- `arknights_global`
- `endfield_global`
- 键位映射编辑
- 热更新资源包选择
- 账号/UID 相关数据读取

## 用户需求

1. 在明日方舟官服和终末地官服的游戏设置页中，可以读取并修改常用显示设置。
2. 修改后点击“应用”时写入游戏实际使用的注册表位置。
3. B 服先不接入，等官服验证无问题后再实现。
4. 不读取或展示登录缓存、账号 token、UID 私有数据。

## 功能要求

### 分辨率/窗口模式

- 对 `arknights_cn` 和 `endfield_cn` 启用现有分辨率设置 UI。
- 读取并写入：
  - `Screenmanager Resolution Width_h182942802`
  - `Screenmanager Resolution Height_h2627697771`
  - `Screenmanager Fullscreen mode_h3630240806`
  - `common_setting_h2012961537.resolutionSetting`
- 保持现有米哈游游戏行为不变。

### 帧率设置

- 对 `arknights_cn` 和 `endfield_cn` 启用鹰角专用帧率下拉框：30 / 60 / 120。
- 明日方舟官服读取并写入 `common_setting_h2012961537.fpsStrategy`：
  - 30 FPS -> `0`
  - 60 FPS -> `1`
  - 120 FPS -> `2`
- 终末地官服读取并写入 `video_frame_rate_8_h697513772`：
  - 30 FPS -> `3000`
  - 60 FPS -> `2000`
  - 120 FPS -> `1000`

### 图形/音量设置

- 本次不新增音量 UI，也不新增未被调用的服务接口。
- 已确认明日方舟部分图形/音量字段位于 `common_setting_h2012961537`，后续设计 UI 时再按控件和验证规则接入。
- 本次写入 `common_setting_h2012961537` 时必须保留这些未知/未编辑字段，不得覆盖整份设置为仅包含分辨率或帧率。

## 非功能要求

- 注册表键名集中定义，不在 UI 事件里散落硬编码。
- 对缺失注册表值使用明确默认值；对 malformed JSON 不静默伪造成功，调用方应能暴露异常或失败。
- 不触碰账号、登录缓存、SDK cache、`ClientData/User/<uid>` 等隐私/业务缓存。
- 不影响现有米哈游游戏设置读写。

## 验收标准

1. `arknights_cn` 和 `endfield_cn` 的 `GameSettingPage` 分辨率区域启用。
2. 读取官服注册表时能得到分辨率、全屏状态；缺失时页面仍可加载且不崩溃。
3. 点击应用后，明日方舟官服的 Unity 分辨率键与 `common_setting_h2012961537.resolutionSetting` 同步更新；终末地官服的 Unity 分辨率键与 `video_*` 分辨率键同步更新。
4. 点击应用后，明日方舟官服 `fpsStrategy` 与终末地官服 `video_frame_rate_8_h697513772` 按 30/60/120 映射写入。
5. `arknights_bilibili` / `endfield_bilibili` 不因本次改动启用新读写路径。
6. 快速编译检查通过；若可用，运行契约测试或相关最小测试。
