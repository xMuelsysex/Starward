# 五款游戏 Mod 工作区、市场与启动接入

决策状态：2026-12-06 已确认独立管理与专用启动的产品边界；2026-12-08 已确认市场方案并完成工作区和市场源码接线。2026-12-25 已接通完整 XXMI 兼容启动源码，编译和实机验证待完成。
适用范围：Starward 正式 Windows 客户端的原神、崩坏：星穹铁道、绝区零、崩坏 3、明日方舟：终末地。

## 权威来源

- 领域术语、配置归属和用户操作规则：[根 CONTEXT.md](../../../../CONTEXT.md)。
- 工程通用要求：[AGENTS.md](../../../../AGENTS.md)。
- 本文负责加载器适配、市场来源、接线和证据要求；本地管理的访谈与阶段证据见独立模块任务 `.pi/tasks/2026-12-06-five-game-mod-integration/task.md`（本地记录）。

## 目标与首版范围

在 Starward 原生界面提供公开 Mod 市场、本地文件夹/压缩包导入、目录内容列表、启停和组合预设，并提供单独的“Mod 启动”入口。正式国服/国际服优先，实际支持以项目已有客户端身份及对应 importer 的适配为准。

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
- 日常 Mod 启动由 Starward 调用已配置环境，使用上游 `--nogui --xxmi <importer>` 流程；首次配置、更新与错误可能出现上游交互。离线包导入只描述本地交付方式，XXMI 自身的更新和联网行为另行核对。
- 每个游戏安装目录配独立环境，以承载 CONTEXT 中确认的目录级配置。当前公开 CLI 的 `--xxmi` 选择器本身只选择 importer；核对加载环境的目标游戏路径属于绑定流程。保持单一明确目标，路径不匹配时清楚显示原因。
- 直接管理用户绑定的现有 Mods 目录；独立环境及其 Mod 目录绑定关系需在用户操作时清楚呈现。导入和启停影响该绑定目录，保留原始用户内容与明确失败信息。重名导入的覆盖/删除等破坏性动作遵循项目独立确认规则。
- Mod 与现有 Shader 首版采用分别启动路径；Mod 启动保留原 Shader 配置。原有普通启动行为保持。
- 按 CONTEXT 中的游戏退出后应用规则处理有效文件与预设变更。首版围绕启动时选择展开，运行中即时重载保持范围外。

## 分阶段交付与工作区边界

1. **独立模块阶段**：实现独立的 Mod 数据、文件管理、目录级配置与原生管理视图。加载环境绑定/离线导入和官方下载入口在该模块范围内。2026-12-06 已获得开始确认；当前源码提供这些能力及启动参数生成，应用入口可达性由接线阶段完成。
2. **工作区与市场阶段**：2026-12-08 接入游戏启动页的 Mod 工作区及所需服务，复用现有多目录身份与本地管理视图。普通启动、Shade 入口和安装管线保持原行为。
3. **专用 Mod 启动阶段**：游戏主页只在支持的游戏显示 Mod 启动，版本检查期间及非可启动状态禁用。未绑定或只有管理副本时提供「配置并启动」和工作区入口；明确确认后才准备新副本，不回退普通启动。工作区源码接线、桌面入口可达和真实 Mod 加载各自需要对应证据。

## 本地管理实现与启动交接契约

- 实现目录为 `src/Starward/Features/Mods/`；根 `mod.config.json` 是 importer、支持区服、XXMI 文件布局、启动参数、归档格式与启停规则的单一参数来源，由主项目复制到输出及发布目录。当前格式为 ZIP/7z，复用现有 SharpSevenZip 依赖；独立阶段保持第三方核心与二进制独立。
- `AppConfig` 注册单例 `ModManagementService`，根目录为 `Path.Join(AppConfig.UserDataFolder!, "Mods")`，参数使用 `ModSettings.Current`。同一个服务串行处理有效变更，写入前按 GameBiz 与实际路径核对仍登记的安装目录（包含国际服子包），通过 `GameLauncherService.HasBlockingGameProcessAsync` 检查目标目录的占用，包括挂起进程。文件复制或解压结束后，导入在发布前重新检查目标和运行状态，Mod 导入同时复核启用与停用名称冲突。跨应用进程同时写入，以及完成判定后外部启动游戏的竞态保持未验。
- 工作区通过当前游戏的已登记目录选择目标，使用 `ModPage.InitializeAsync(service, gameBiz, installPath)` 显示本地管理；配置归属通过 `GetInstallation` 生成的 GameBiz＋实际安装目录确定。安装、环境和 Mods 目录解析 junction/symlink 后比较，避免同一物理目录被不同路径重复绑定。环境根、importer 与 Mods 任意交叉重叠的另一配置会报告冲突。首版配置存于根目录的 `profiles/<GUID>.json`，启停事实从绑定目录读取；预设只保存可管理目录的目标集合。
- `InspectEnvironment` 读取 XXMI 根的 `XXMI Launcher Config.json`，核对 `Importers.<importer>.Importer.game_folder/importer_folder`、必要组件与 `d3dx.ini` 的上游 Include 规则。每次管理或生成启动参数通过 `ValidateEnvironment` 核对当前绑定，完整环境重读 Launcher 配置；目录变化需重新绑定。合法外置 importer 可绑定并在页面显示；完整离线副本要求 importer 和 Mods 都在副本内，绝对路径仍指向源的配置需用户在副本中调整后绑定。已有 XXMI 配置保持原样。官方便携版按 Resources/Bin 下的程序向上两级定位根目录，同时保留根目录直接放置程序的旧布局。
- 首次确认后仅向新 environments/<GUID> 部署。上游 [v2.5.0](https://github.com/SpectrumQT/XXMI-Launcher/blob/v2.5.0/src/xxmi_launcher/core/application.py#L335-L339) 对未安装适配器跳过常规更新。便携版按发布摘要校验；mod.config.json 中各 Release 固定 ZIP 版本、发布摘要、上游公钥及发布签名，运行库另固定 Manifest.json 摘要。升级时同步复核包布局、依赖、签名和安装指令；不复用市场大小缓存。新目录无需安装前清理，拒绝额外安装步骤，PreLaunch 仍交给官方程序。原神沿用默认关闭的解锁帧率选项，不预装可选工具。
- 校验运行库及部署副本签名，填写游戏目录，复查原绑定并复制独立管理的 Mods 后才绑定。仅本次自动部署的绑定记录 LaunchConfirmed，手动绑定及切换历史重置，旧配置默认仍确认。绑定前失败保留副本和旧绑定；绑定后可重试或切回历史。官方更新和提示仍可能出现。VC++ x64、签名运行验证及游戏效果未验。
- 本地管理还可直接绑定已部署的 Importer。配置中 `LauncherPath` 须显式为 `null`，原完整环境仍保存路径。直接绑定不读取 Launcher 配置，不能据此核实游戏路径或区服；按用户所选安装目录隔离。每次管理重查 `Core/<importer>/main.ini` 的 `global $version`、必要组件、Include 规则及实际目录；版本仅供展示，不代表兼容或可信。此模式拒绝生成启动参数，不执行运行库。
- 独立管理副本：按根配置 Games[].Package 和 Libraries 查询 GitHub 最新正式版，严格匹配 v三段版本、附件名和下载地址，按附件 ID 缓存于 component-cache。缓存只核对大小，不证明签名或兼容性。手选可信适配 ZIP 和公共库 ZIP 后，分别按唯一 d3dx.ini 和 d3d11.dll 定位，复制适配目录与必需 DLL 至新 environments/<GUID>/<importer>，不运行包命令。校验目录和游戏停止状态后才绑定。上游 EFMI 和 XXMI-Libs 发布页提示使用 Launcher，副本不等价于上游安装。
- 每次换绑在同一 profile 保存 History（最近优先）和 BoundVersion（可空），旧配置缺省无历史。切换时重查路径、占用及环境；历史不锁定目录、不备份文件，外部更改须以当前磁盘为准。预设仍按游戏安装目录保存。
- 当前目录管理使用上游 `include_recursive = Mods`、`exclude_recursive = DISABLED*` 协议；停用通过目录名增加 `DISABLED_`，启用移除停用标记。子目录及 INI 内部开关保持原样，根 INI、链接项和重复停用标记项仅列出。重名、缺失目录和已改变的预设清楚报错，部分 IO 完成后按磁盘现状刷新。
- Mod 导入在实际 Mods 的父目录下 `Starward-Imports/<GUID>/<名称>` 暂存，确认内容后以同盘改名发布；失败或取消保留显式路径，保持活动 Mods 列表原样。完整环境导入至服务根 `environments/<GUID>`，源内容保持原样。当前成功导入可能留下空的暂存父目录；本阶段保持保留策略，清理需独立授权。
- 游戏主页确认当前目录、Launcher 与 Mods 后通过 GameLauncherService.StartModGameAsync 调用完整环境，沿用鹰角切服确认，不走普通启动、CMD 或 Shader。启动范围按 GameId 与普通启动和卸载互斥；环境变更锁内再次核对绑定并启动，等待期间阻止该游戏的 Mod 变更。不提供脱离 Launcher 的宿主。
- 启动前拒绝当前会话已有同名进程；交接后即使页面卸载仍按 mod.config.json 中 GameDetectionTimeoutSeconds、GameDetectionIntervalMilliseconds 等待（初值沿用 Shade 的 300 秒、1000 毫秒）。只对同会话、非挂起、可核实程序名和实际目录的进程提交 PID 计时。超时不终止外部进程，迟到启动和跨进程竞态未覆盖。Launcher 进程创建、游戏匹配、时长落库和视觉 Mod 效果分别验证。

## 市场来源与导入边界

2026-12-26 终末地国服工作区，x64 1.0.0 隔离桌面验收：

| 功能 | 状态 | 已验证边界 |
| --- | --- | --- |
| 刷新本页 | 基本实现 | GameBanana 断网后重新请求；GitHub 样例清单可刷新，空搜索结果刷新后仍为空。沿用已提交的查询和页码。 |
| 刷新详情与离线来源信息 | 基本实现 | 测试副本额外配置虚构 GitHub 条目，详情失败后重试仍显示清单许可，原站按钮可用、下载禁用。未打开外部链接。 |
| 刷新目录和附件 | 基本实现（无安装目录场景） | 窗口打开后新增样例 ZIP，可刷新发现并保留选择；未定位游戏时导入禁用，本地管理提示如何刷新。真实目录切换、导入待验。 |

隔离实例主动拒绝 HTTP，请求失败仅证明重试路径。样例不属于正式收录清单，不据此推断线上可用性。

- `mod.config.json` 的 `Market` 节点集中维护提供方地址、GameBanana 游戏映射和 GitHub 收录清单。市场在当前适配游戏至少有一个配置来源时展示；浏览、搜索和下载独立于安装目录及游戏进程状态。本地配置和导入以窗口中选定、仍登记且存在的安装目录为准。
- **更多来源**：`Market.ExternalSites` 按 `GameBiz.Game` 映射已核对的游戏专区，仅在市场页有匹配时显示菜单。用户点击后用浏览器打开不含登录信息的 HTTPS 地址，不传搜索词，不接入站内搜索、直下或自动导入。Nexus Mods 覆盖原神、星铁、绝区零、终末地；[3DM 站点地图](https://mod.3dmgame.com/sitemap/games-0.xml) 收录原神、星铁、终末地。旧配置省略该字段时保留原有市场。
- **GameBanana**：通过公开 API v11 `Mod/Index` 按游戏和名称取分页列表，以 `_aMetadata._bIsComplete` 判定末页；详情使用 `Mod/{id}/ProfilePage`，原站地址来自 `_sProfileUrl`。首版提供浏览、搜索、详情和原站链接；确认站点与作者允许第三方直下之前，附件交由原站处理。
- **GitHub**：仅展示项目收录的公开开源仓库。收录时核对上游许可、目标游戏、作者发布的 Mod 用途和实际附件名，再写入清单。下载使用最新正式 Release 中名称精确匹配、状态为 `uploaded` 的作者附件，格式沿用本地导入能力；GitHub 自动生成的源码包保持在下载范围外。首条记录为原神 `SinsOfSeven/TexFx`（CC BY-SA 4.0，`TexFx-main.zip`）。许可、来源和原站入口保留，附件由原站直接提供。
- 下载先写入 `UserDataFolder/Mods/market-downloads/<游戏>/<owner>/<repo>/<附件 ID>/` 下的 `.partial` 文件，与 Release 记录大小一致后改名为最终附件；已完成附件从磁盘重新列出。下载阶段不写入游戏安装目录。仅用户在确认框核对附件与目标后才导入；缺目录、缺绑定环境、游戏运行中或重名均保留附件，由用户自行重试，不排队。通过本地同一暂存与发布流程将市场导入项初始发布为停用目录；手选本地资源保留原导入行为。

### 公开协议依据

- XXMI Launcher 研究快照 `4f5ef31cc237394568119f9feac2d99f44665466`：`src/xxmi_launcher/core/config_manager.py:35–36` 给出根配置文件；`core/application.py:68–83` 给出 CLI；`core/packages/model_importers/model_importer.py:95–100` 处理相对/绝对 importer 路径；`core/packages/migoto_package.py:313–324` 定义运行组件位置；`core/path_manager.py:152` 与 `core/package_manager.py:91` 给出 Resources/Packages 布局。
- 各包 `d3dx.ini` 的 Include 规则：[GIMI](https://github.com/SilentNightSound/GIMI-Package/blob/main/GIMI/d3dx.ini)、[SRMI](https://github.com/SpectrumQT/SRMI-TEST/blob/main/SRMI/d3dx.ini)、[ZZMI](https://github.com/leotorrez/ZZMI-Package/blob/main/ZZMI/d3dx.ini)、[HIMI](https://github.com/leotorrez/HIMI-Package/blob/main/HIMI/d3dx.ini)、[EFMI](https://github.com/SpectrumQT/EFMI-Package/blob/main/EFMI/d3dx.ini)。读取的五包均含上述 Mods/DISABLED 规则；这些源码证据支持当前适配参数，实际已安装版本需按绑定结果和后续授权核对。

## 范围外与验证边界

- 范围外：B 服、测试服、云客户端、其他游戏、市场自动导入或启用、角色/模型创作编辑器、运行中热切换、Mod＋Shader 双加载、自制注入核心和游戏服务端数值修改。
- 任何测试均按当前项目限制暂停；构建、打包、真实目录变更、游戏/加载器执行、注入和账号访问分别需要相应授权。源码实现授权本身只覆盖代码与记录。
- 公开 API 响应、发布网页与静态接线检查分别证明字段或附件清单、源码结构。2026-12-08 核对了 GameBanana 返回的分页与空列表字段，以及 [TexFx 1_066 的作者附件](https://github.com/SinsOfSeven/TexFx/releases/expanded_assets/1_066)；GitHub REST 请求被未认证速率限制。工作区打包和隔离桌面覆盖见上表；客户端联网、真实下载导入、Mod 归档解压、五款运行兼容和账号风险保持未验。XXMI 进程启动、游戏进程发现和视觉 Mod 成功分别具有不同证据边界。
- 本地提交遵循目标工作树自动提交约定，按明确路径分离本轮文件；推送、tag、发布和部署继续分别授权。
