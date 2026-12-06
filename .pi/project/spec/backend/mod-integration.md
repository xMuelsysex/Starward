# 五款游戏 Mod 管理与启动接入

决策状态：2026-12-06 三轮访谈已确认首版产品边界，主人已确认开始独立模块；独立源码已实现并完成静态复核，应用接线与编译、实机验证待完成。
适用范围：Starward 正式 Windows 客户端的原神、崩坏：星穹铁道、绝区零、崩坏 3、明日方舟：终末地。

## 权威来源

- 领域术语、配置归属和用户操作规则：[根 CONTEXT.md](../../../../CONTEXT.md)。
- 工程通用要求：[AGENTS.md](../../../../AGENTS.md)。
- 本文负责加载器适配边界、交付阶段和证据要求；访谈过程、当前工作区与检查记录见[任务](../../../tasks/2026-12-06-five-game-mod-integration/task.md)。

## 目标与首版范围

在 Starward 原生界面提供本地 Mod 文件夹/压缩包导入、目录内容列表、启用停用、组合预设和独立的“使用 Mod 启动”。正式国服/国际服优先，实际支持以项目已有客户端身份及对应 importer 的适配为准。

| 游戏家族 | 首版外部加载器映射 |
| --- | --- |
| `hk4e` 原神 | GIMI |
| `hkrpg` 星穹铁道 | SRMI |
| `nap` 绝区零 | ZZMI |
| `bh3` 崩坏 3 | HIMI |
| `endfield` 终末地 | EFMI |

映射来自 [XXMI 公开仓库支持表](https://github.com/SpectrumQT/XXMI-Launcher#included-model-importers)，只证明对应加载器存在。研究读取的源码快照为 `4f5ef31cc237394568119f9feac2d99f44665466`；每款的具体客户端版本、图形接口及实际加载效果须独立报告证据。

## 已确认取舍

- 采用 Starward 原生管理界面和独立 XXMI 加载环境；支持完整离线环境导入，缺少环境时提供官方下载引导与路径绑定。加载核心及其许可保持独立，Starward 的 MIT 许可继续沿用。复制或再分发外部二进制时按实际组件核对许可。
- 日常 Mod 启动由 Starward 调用已配置环境，预期使用上游 `--nogui --xxmi <importer>` 流程；首次配置、更新与错误可能出现上游交互。离线包导入只描述本地交付方式，XXMI 自身的更新和联网行为另行核对。
- 每个游戏安装目录配独立环境，以承载 CONTEXT 中确认的目录级配置。当前公开 CLI 的 `--xxmi` 选择器本身只选择 importer；核对加载环境的目标游戏路径属于绑定流程。保持单一明确目标，路径不匹配时清楚显示原因。
- 直接管理用户绑定的现有 Mods 目录；独立环境及其 Mod 目录绑定关系需在用户操作时清楚呈现。导入和启停影响该绑定目录，保留原始用户内容与明确失败信息。重名导入的覆盖/删除等破坏性动作遵循项目独立确认规则。
- Mod 与现有 Shader 首版采用分别启动路径；Mod 启动保留原 Shader 配置。原有普通启动行为保持。
- 按 CONTEXT 中的游戏退出后应用规则处理有效文件与预设变更。首版围绕启动时选择展开，运行中即时重载保持范围外。

## 分阶段交付与工作区边界

1. **独立模块阶段**：实现独立的 Mod 数据、文件管理、目录级配置与原生管理视图。加载环境绑定/离线导入和官方下载入口在该模块范围内。2026-12-06 已获得开始确认；当前源码提供这些能力及启动参数生成，应用入口可达性由接线阶段完成。
2. **接线阶段**：主人明确完成已有任务交接后，再连接游戏导航、启动页按钮、实际启动/记时链和所需服务注册。现有启动链、选择器及安装管线有其他任务修改，独立阶段保持这些既有文件原样。
3. 独立模块、应用入口可达和真实 Mod 启动分别描述状态；接线待交接时，交付说明保留该阻塞。

## 独立模块实现与交接契约

- 实现目录为 `src/Starward/Features/Mods/`；根 `mod.config.json` 是 importer、支持区服、XXMI 文件布局、启动参数、归档格式与启停规则的单一参数来源，由主项目复制到输出及发布目录。当前格式为 ZIP/7z，复用现有 SharpSevenZip 依赖；独立阶段保持第三方核心与二进制独立。
- 接线方创建一个应用级 `ModManagementService`，根目录传入 `Path.Join(AppConfig.UserDataFolder!, "Mods")`，参数使用 `ModSettings.Current`。第三个构造参数提供既有启动服务的运行状态委托 `Func<ModInstallation, CancellationToken, Task<bool>>`；所有有效变更经过同一个服务实例的串行入口与退出游戏判定。跨独立应用进程的同时写入、检查后外部启动游戏的竞态保持未验，接线时沿用现有启动所有权。
- 页面入口为 `ModPage.InitializeAsync(service, gameBiz, installPath)`；配置归属通过 `GetInstallation` 生成的 GameBiz＋实际安装目录确定。安装、环境和 Mods 目录解析 junction/symlink 后比较，避免同一物理目录被不同路径重复绑定。环境根、importer 与 Mods 任意交叉重叠的另一配置会报告冲突。首版配置存于根目录的 `profiles/<GUID>.json`，启停事实从绑定目录读取；预设只保存可管理目录的目标集合。
- `InspectEnvironment` 读取 XXMI 根的 `XXMI Launcher Config.json`，核对 `Importers.<importer>.Importer.game_folder/importer_folder`、必要组件与 `d3dx.ini` 的上游 Include 规则。每次管理或生成启动参数通过 `GetBoundEnvironment` 重读当前配置；目录变化需重新绑定。合法外置 importer 可绑定并在页面显示；完整离线副本要求 importer 和 Mods 都在副本内，绝对路径仍指向源的配置需用户在副本中调整后绑定。Starward 保持 XXMI 配置原样。
- 当前目录管理使用上游 `include_recursive = Mods`、`exclude_recursive = DISABLED*` 协议；停用通过目录名增加 `DISABLED_`，启用移除停用标记。子目录及 INI 内部开关保持原样，根 INI、链接项和重复停用标记项仅列出。重名、缺失目录和已改变的预设清楚报错，部分 IO 完成后按磁盘现状刷新。
- Mod 导入在实际 Mods 的父目录下 `Starward-Imports/<GUID>/<名称>` 暂存，确认内容后以同盘改名发布；失败或取消保留显式路径，保持活动 Mods 列表原样。完整环境导入至服务根 `environments/<GUID>`，源内容保持原样。当前成功导入可能留下空的暂存父目录；本阶段保持保留策略，清理需独立授权。
- `GetLaunchStartInfo(installation)` 仅生成外部 XXMI 的 `ProcessStartInfo`。接线方仍须持有现有启动范围、识别真实游戏进程并登记时长，分别报告外部进程创建、游戏启动及视觉 Mod 结果；该方法本身保持游戏进程原样。独立模块当前无导航、DI 注册或实际游戏启动调用方，原有普通启动和 Shade 入口保持原样。

### 公开协议依据

- XXMI Launcher 研究快照 `4f5ef31cc237394568119f9feac2d99f44665466`：`src/xxmi_launcher/core/config_manager.py:35–36` 给出根配置文件；`core/application.py:68–83` 给出 CLI；`core/packages/model_importers/model_importer.py:95–100` 处理相对/绝对 importer 路径；`core/packages/migoto_package.py:313–324` 定义运行组件位置；`core/path_manager.py:152` 与 `core/package_manager.py:91` 给出 Resources/Packages 布局。
- 各包 `d3dx.ini` 的 Include 规则：[GIMI](https://github.com/SilentNightSound/GIMI-Package/blob/main/GIMI/d3dx.ini)、[SRMI](https://github.com/SpectrumQT/SRMI-TEST/blob/main/SRMI/d3dx.ini)、[ZZMI](https://github.com/leotorrez/ZZMI-Package/blob/main/ZZMI/d3dx.ini)、[HIMI](https://github.com/leotorrez/HIMI-Package/blob/main/HIMI/d3dx.ini)、[EFMI](https://github.com/SpectrumQT/EFMI-Package/blob/main/EFMI/d3dx.ini)。读取的五包均含上述 Mods/DISABLED 规则；这些源码证据支持当前适配参数，实际已安装版本需按绑定结果和后续授权核对。

## 范围外与验证边界

- 本轮保持范围外：B 服、测试服、云客户端、其他游戏、在线 Mod 商店、角色/模型创作编辑器、运行中热切换、Mod＋Shader 双加载、自制注入核心和游戏服务端数值修改。
- 任何测试均按当前项目限制暂停；构建、打包、真实目录变更、游戏/加载器执行、注入和账号访问分别需要相应授权。源码实现授权本身只覆盖代码与记录。
- 当前完成证据为公开文档/源码研究、三轮用户确认、主会话源码回读及两路独立静态复核；编译、页面可达、归档实际解压、五款运行兼容及账号风险保持未验。XXMI 进程启动、游戏进程发现和视觉 Mod 成功分别具有不同证据边界。
- 本地提交遵循目标工作树自动提交约定，按明确路径分离本轮文件；推送、tag、发布和部署继续分别授权。
