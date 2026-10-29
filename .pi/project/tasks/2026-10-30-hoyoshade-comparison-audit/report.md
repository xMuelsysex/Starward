# HoYoShade-Hub 静态对照审计

日期：2026-10-30；本文件包含第二轮全入口复核，作为合并后的唯一发现清单。范围：现有工作区实现、Git 交付范围及已有便携包证据。业务源码保持原样；全部测试、重新构建、应用启动、注入、组件安装、日志采集和系统操作均未执行。

## 结论与证据口径

现有实现覆盖了此前盘点的 13 个功能组的主要入口；功能等价性仍有明确缺口。此前“全功能接入”的表述应收紧为“主要入口已接入、存在下述差异、真实行为待验”。第二轮保留 D1、F1–F10，补充 F11、F12，合计 1 项交付缺口、12 项功能/语义差异（3 项 P1、10 项 P2）；另将权限前提及既定适配单列。本报告中的代码事实经主会话回读；影响属于静态推断，未做运行复现。

- 上游：`DuolaD/HoYoShade-Hub`，HEAD/main `92fd08aa006e3da87526059f5bde162f08969d9e`；只读副本 `C:/Users/Muelsyse/.x-repo/github.com/DuolaD/HoYoShade-Hub`。该提交与原矩阵相同。
- 本地：首轮核对时 main/origin/main 均为 `421048c34dde1a1bf220c135c3d3544e90be2acf`。第二轮核对时 main 为 `b21856ded950def86e09a8ebc87f70efceda6aca`（首轮报告提交），origin/main 仍为 `421048c34dde1a1bf220c135c3d3544e90be2acf`，本地领先 1 个提交。下文行号对应审计时工作区；后续文档提交独立记录，不改变业务代码的交付状态。
- 包体：`build/Starward_1.0.0_x64.zip`，107892063 bytes、786 项。既有完整 x64 Release 构建与打包均 exit 0；`local-data/build/2026-10-29-release-repackage/package-summary.json` 记录参数副本一致、运行数据条目为零。包体取自包含未提交改动的工作区。
- 优先级：P1 为交付或核心使用链路缺口，P2 为能力/语义差异及有条件的运行风险，P3 为诊断与体验差异。修复负责人均为后续实现任务；本轮仅审计，修复授权待主人确认。

## 已确认发现

### D1 · P1 · 远端提交范围缺少整个 Shade 实现

**事实**：`git ls-tree -r --name-only HEAD -- src/Starward/Features/Shade shade.config.json docs/HoYoShade.md` 输出为空。9 个 Shade 源码文件、根参数、许可和使用说明仍为未跟踪文件，DI、页面/启动挂接及项目文件也在本地修改中。此前推送成功覆盖的是当时已提交内容。

**影响**：从当前远端重新检出得到的代码缺少本地 Shade 模块；本地 ZIP 与远端提交代表不同候选。后续交付需先明确纳入的逻辑变更集，再分别取得提交及包体证据。当前工作区还包含素材和文档迁移，禁止整树暂存混入。

### F1 · P1 · 本地区服/内测服的 Shade 入口与启动链缺失

**本地证据**：

- `src/Starward/Features/GameFeatureConfig.cs:80-83` 对 `IsLocalOnly()` 提前返回，仅给 `GameLauncherPage`；Shade 追加发生在 `src/Starward/Features/GameFeatureConfig.cs:105-108`。
- `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:735-750` 非 HoYoPlay 路线调用 `StartGameAsync(CurrentGameBiz)` 后返回；Shade 确认和重载调用在 `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:761-772`。
- `src/Starward/Features/GameLauncher/GameLauncherService.cs:549-631` 的 `StartGameAsync(GameBiz gameBiz)` 只处理普通/自定义启动与时长；Shade 路线在 GameId 重载。
- `shade.config.json:4` 支持家族仅 `hk4e`、`hkrpg`、`nap`、`bh3`；新家族 `hyg/pp`、`abc/hna` 当前未配置。

**上游证据**：`src/HoYoShadeHub/Features/GameLauncher/GameLauncherPage.xaml.cs:1320-1508` 在统一启动入口处理 Shade/插件组合；`src/HoYoShadeHub/Features/GameLauncher/GameLauncherPage.xaml.cs:952-954` 允许 Beta 客户端按文件存在启动。

**影响**：即使本地选择器能选到相关内测服，同一家族的本地区服仍无法进入 Shade 页面或联动启动。新增支持还需分别确认运行时兼容性；扩大配置范围本身仅能改变入口。

### F2 · P2 · 部分本地客户端的可执行文件映射与上游不同

**证据**：`game-selector.config.json:31-32` 将 `nap_beta_prebeta` 和 `nap_beta_postbeta` 都设为 `ZenlessZoneZero.exe`；上游 `src/HoYoShadeHub/Features/GameLauncher/GameLauncherService.cs:279-284` 分别映射 `ZZZ.exe`、`ZenlessZoneZeroBeta.exe`，另有 `PetitPlanet.exe`、`NexusAnima.exe`。本地新家族区服没有 `executableName`，仅支持现有自定义启动。`src/Starward/Features/GameLauncher/GameLauncherService.cs:418-420` 直接使用根目录映射。

**影响**：按上游命名布局安装的两个绝区零测试客户端会遭遇找不到目标文件；新家族缺少自动识别。具体客户端版本的真实文件名仍需文件证据，后续修复应更新唯一根参数来源。

### F3 · P1 · 游戏内另存的新预设脱离后续会话及列表

**证据**：`src/Starward/Features/Shade/ShadeService.cs:206-214` 每次新建 GUID 会话、复制包并固定使用 `Presets/Starward.ini`；`src/Starward/Features/Shade/ShadeService.cs:245-249` 退出仅回写这个文件。`src/Starward/Features/Shade/ShadeService.cs:79-85` 的预设列表只枚举包预设与 `presets/<GameBiz>`。上游 `src/HoYoShadeHub/Features/GameLauncher/GameLauncherPage.xaml.cs:1356` 使用固定框架目录，其预设没有本地 GUID 会话隔离层。

**影响**：在会话目录“另存为”的新 INI 保留在旧会话中，列表和下次新会话均不继承；切换到其他已有预设后的实际回写语义也待核。文件仍在磁盘，报告不宣称物理删除。当前单一预设文件的时间戳冲突保护确实存在。

### F4 · P2 · DX12 开关的参数和作用范围与上游不同

**证据**：`src/Starward/Features/Shade/ShadeLaunchService.cs:32-35` 仅普通游戏模式追加 `-force-d3d12`；上游 `src/HoYoShadeHub/Features/GameLauncher/GameLauncherService.cs:423-426` 使用 `-use-d3d12`，并在 `src/HoYoShadeHub/Features/GameLauncher/GameLauncherPage.xaml.cs:979-1035` 查询 DX 配置/支持情况。

**影响**：当前参数与上游实际启动参数不一致，其他模式也不消费该开关。是否被具体游戏接受尚未执行验证；该勾选项的兼容性证据存在缺口。

### F5 · P2 · 外部 Starward 启动缺少所选安装目录

**证据**：`src/Starward/Features/Shade/ShadeLaunchService.cs:25-31` 直接执行所选 EXE，仅传 `startgame --biz <biz>`。上游 `src/HoYoShadeHub/Features/GameLauncher/GameLauncherPage.xaml.cs:1842-1854` 构造 `starward://startgame/{gameBiz}?install_path={encodedPath}`。

**影响**：外部程序按自身配置选安装目录，多安装场景可能启动另一份客户端；本地注入器等待的目标与用户选择的目录可能分离。目标检测参数为 300 秒、1000 ms，READY 等待为 30 秒；两种超时分别承担不同职责。

### F6 · P2 · 基础/全量安装中的 Addon 选择语义不同

**证据**：`src/Starward/Features/Shade/ShadeInstallService.cs:105` 对效果和 Addon 共用 `Basic = required || Enabled`；`src/Starward/Features/Shade/ShadePage.xaml.cs:155` 一键安装和 `src/Starward/Features/Shade/ShadePage.xaml.cs:170-171` 全量/基础选择按 URL/Basic 选取。上游 `src/HoYoShadeHub.RPC/HoYoShadeInstall/HoYoShadeInstallController.cs:104-118` 全量只选 Enabled Addon，基础模式的 Addon 集合为空。

**影响**：相同安装名称在本地可能纳入上游基础模式排除的 Addon，或纳入 Enabled 关闭但有 URL 的 Addon。具体清单及实际载入结果未执行。

### F7 · P2 · 启动更新只跟踪稳定版，预览偏好未持久化接入

**证据**：`src/Starward/Features/Shade/ShadeInstallService.cs:31` 固定 `GetReleasesAsync(false, token)`；页面 `ShowPreview` 只参与手动刷新。上游 `src/HoYoShadeHub/Features/ViewHost/MainView.xaml.cs:130-147` 向两套框架更新检查传递持久化 `EnableHoYoShadePreviewChannel`。

**影响**：手动安装预览版本后，启动检查无法按预览通道提示更新；当前单一更新开关与上游双框架独立开关也有粒度差异。

### F8 · P2 · 诊断 ZIP 原样复制完整日志

**证据**：`src/Starward/Features/Shade/ShadeToolService.cs:139-150` 通过 `input.CopyTo(output)` 写入 `Starward.log`。上游 `src/HoYoShadeHub/Features/Toolbox/DiagnosticService.cs:825-842` 导出前调用 `Sanitize`，`src/HoYoShadeHub/Features/Toolbox/DiagnosticService.cs:872-900` 处理用户目录及已知账号值。

**影响**：本地已有导出隐私提示，但分享原始日志仍有额外的私人路径/账号内容暴露风险。本轮没有读取真实日志，也没有生成诊断 ZIP，实际敏感内容是否存在保持未知。

### F9 · P2 · 标准 DoH 缺少上游的双栈查询和端点自举

**证据**：`src/Starward/Features/Shade/ShadeNetworkService.cs:196-205` 用普通 `HttpClient` 请求 DoH 端点，DNS 问题固定为 A（`00 00 01 00 01`）；解析器虽能读取 AAAA，查询路径仅请求 A。上游 `src/HoYoShadeHub.Core/Networking/DohService.cs:64-106` 有端点自举地址，`src/HoYoShadeHub.Core/Networking/DohService.cs:495-497`、`src/HoYoShadeHub.Core/Networking/DohService.cs:640-652` 按本地网络查询 A/AAAA。

**影响**：IPv6-only/AAAA-only 目标，以及系统 DNS 无法解析 DoH 主机的网络环境，可能在启用本地 DoH 后继续失败。真实网络环境与端点均未验证。

### F10 · P2 · 备份能力覆盖整树 ZIP，缺少上游的选择恢复工作流

**证据**：`src/Starward/Features/Shade/ShadeService.cs:114-164` 导出整树 ZIP，恢复时保留旧根并切换新根。上游 `src/HoYoShadeHub.Core/HoYoShade/ShadeBackupRestoreService.cs:16-67` 有预设冲突/内容选项，`src/HoYoShadeHub.Core/HoYoShade/ShadeBackupRestoreService.cs:240-260` 写 manifest 并支持 ZIP/7z，`src/HoYoShadeHub.Core/HoYoShade/ShadeBackupRestoreService.cs:303` 提供预览，恢复路径提供按项处理。

**影响**：现有“备份/恢复”入口覆盖本地整树迁移；选择性备份、备份内容预览、同名预设合并/跳过与上游 7z 包互通仍有能力缺口。恢复失败的回滚和旧根保留确实存在，禁止将其描述为完全无恢复保障。

### F11 · P2 · 一键安装生成的新包没有继承既有包预设

**本地证据**：`src/Starward/Features/Shade/ShadePage.xaml.cs:148-158` 的一键安装固定获取稳定版本，向 `InstallFrameworkAsync` 传 `previous = null`、`Versioned`；普通安装在 `src/Starward/Features/Shade/ShadePage.xaml.cs:159-163` 传所选旧包与策略。`src/Starward/Features/Shade/ShadeInstallService.cs:128-147` 仅在 previous 非空时携带旧包的 Presets。`src/Starward/Features/Shade/ShadeService.cs:79-85` 仅列当前包与独立用户预设。

**上游证据**：`src/HoYoShadeHub/Features/ViewHost/QuickSetupView.xaml.cs:486-503` 检测既有 Presets/更新模式后选择 SeparateFolder，沿用固定框架目录中的旧预设。

**影响**：已有安装再次点击一键安装后，新包预设列表缺少只存在于旧包内的预设。旧包及独立用户预设仍保留；已绑定旧包的 profile 也继续指向旧包。一键入口固定稳定版/Versioned 属现行约定，本项聚焦同名“版本保留”在两个安装入口中的继承差异，后续需明确首次初始化与再次安装的产品语义。

### F12 · P2 · 已有游戏 INI 只更新五个路径键，新模板其余字段缺少同步

**本地证据**：`src/Starward/Features/Shade/ShadeService.cs:209-221` 每次运行 INIBuild 并读取新生成的 session/ReShade.ini；`src/Starward/Features/Shade/ShadeService.cs:224-234` 在游戏 INI 已存在时以旧文件为底，仅写 PresetPath、EffectSearchPaths、TextureSearchPaths、AddonPath、SavePath。成功保存后后续启动继续走旧文件分支。`src/Starward/Features/Shade/ShadeIniFile.cs:11-37` 保留未触及行。

**上游参照**：`src/HoYoShadeHub/Features/Setting/ResetReShadeIniDialog.xaml.cs:56-93` 直接在固定框架目录运行 INIBuild；本地额外引入游戏目录 INI 的合并层。

**影响与证据缺口**：切换包/组件后，游戏 INI 五键以外的内容仍是旧值；新模板新增或计算出的字段没有进入该合并层。DisabledAddons 等具体字段是否受影响、ReShade 最终读取哪份 INI、哪些字段应保留为用户设置，均需要实际运行时资源及文件读写证据。本机缺少 Sample.ini/INIBuild 的实体或源码，本项确认合并机制与更新传播缺口，运行后果保持待验；直接全量覆盖也会损失用户设置，审计没有指定修复实现。

## 权限与执行前提

**R1 · 权限匹配存在独立未验边界**：上游 `src/HoYoShadeHub/Program.cs:31-56` 默认通过 runas 重启 UI（rpc/playtime 分支另行处理）；`src/HoYoShadeHub/Features/GameLauncher/InjectorHelper.cs:61-145` 在当前进程权限下启动注入器。上游安装另有提权 RPC，注入本身沿用 UI 权限。本地 `src/Starward/Program.cs:22-34` 保持普通启动，`src/Starward/Features/Shade/ShadeLaunchService.cs:44-51` 以当前权限启动 inject，普通目标游戏的 `src/Starward/Features/GameLauncher/GameLauncherService.cs:694` 仍配置 runas。标准权限 UI、管理员目标及受保护游戏目录可能产生权限差异；实际注入和文件修改结果未运行。现合约已明确权限匹配前提，本轮保持 Starward 的权限策略。

## 已定适配与次要差异

这些项目保留现有实现事实；后续产品取舍需独立确认。

- **安装失败语义**：本地 `src/Starward/Features/Shade/ShadeInstallService.cs:68-81` 先完成所选组件下载再派生发布，一项下载失败可终止本目标批次。上游 `src/HoYoShadeHub.RPC/HoYoShadeInstall/HoYoShadeInstallService.cs:639-689` 逐项累计成功/失败。现合约要求失败显式呈现；按成功批次数量描述结果即可。
- **网络策略**：本地为手选下载源、严格 ECH、标准代理与本地 DoH 互斥、网络选项只作用 Shade 模块；上游有自动选源、ECH 回落和更广泛的网络适用范围。本轮没有扩大网络范围或新增回落的授权。
- **会话生命周期**：每次全量复制运行包，旧会话、截图和失败暂存保留，磁盘按会话数量增长；成功退出和关闭联动后游戏 INI 仍保留会话路径，恢复走显式命令。使用说明已列出保留与手动恢复边界。其是否满足期望属于待决设计问题，清理/回滚均未新增执行。
- **摄影与错误说明**：上游 `src/HoYoShadeHub/Features/GameLauncher/GameLauncherPage.xaml.cs:1329-1352` 在 launchingBlenderPlugin 分支检查已运行插件，本地对应模式缺少该检查；单独启动 Shade 的上游路径也有自己的边界。本地 `src/Starward/Features/Shade/ShadeLaunchService.cs:103-108` 对上游 1001/1002/1003/1004 错误只给通用说明。前者影响并发插件启动处置，后者降低诊断定位精度；冲突/退出码均未实测。
- **工具粒度与布局**：本地诊断字段、日志数量、DoH/带宽测速、地区/代理展示、校时端点数量和空间占用分类较少。下载进度/速度、源延迟、NTP/HTTP 查询、显式校时确有实现。双框架的选择/启用在 Shade profile 页集中管理；启动页保留逐次确认。自动校时为根参数配置的 300 秒页面任务，离页即取消。
- **原生信息架构**：欢迎卡片、一键安装、集中到 ShadePage 的六个分页替代独立向导/多设置页。OOBE 文案动画与首次网络状态属于体验/信息粒度差异。
- **任务和安装规则**：本地离页取消当前任务并保留部分下载；采用不可变多版本包与 GUID 预设目录；双框架组件批次要求两个框架已安装。单一 ZIP 资产匹配、结构验证、显式失败均沿用现合约。上游相应的任务管理、版本门禁、可读版本目录、多资产/额外校验流程属于适配差异，本轮没有改变这些规则。
- **重置边界**：本地 `src/Starward/Features/Shade/ShadeInstallService.cs:296-304` 只删会话根 INI，页面已说明游戏配置保留、下次启动重新生成；上游重置立即运行 INIBuild。配置合并的后续传播由 F12 单列，重置入口本身按现有明确范围描述。

## 第二轮覆盖与收敛记录

入口清单静态扫描包含 107 个源/标记文件，其中 31 个 XAML 文件含事件/命令；清单只证明检索范围。四路独立复核分别负责长下载与 RPC、预设/ReShade/备份/截图、设置/工具入口、旧发现反驳与生命周期；主会话回读本地 9 个 Shade 文件、根参数及相关调用链，并复核关键上游分支。各探子均已回收。

| 领域 | 本轮补核的上游文件/链路 | 本地落点与收敛 |
| --- | --- | --- |
| 框架初始化/下载 | HoYoShadeDownloadView.xaml.cs（1893 行）、QuickSetupView.xaml.cs、HoYoShadeInstallController/Service | ShadePage、ShadeInstallService、ShadeNetworkService；F6/F7/F11，其余任务/失败规则分开记录 |
| 预设/ReShade/组件 | PresetsHandlingDialog、ReShadeCustomSelectionDialog、ReShadeDownloadView.xaml.cs（1438 行）、ReShadePackageModels/Service/IniParser | ShadeService/Install/Page；F3/F6/F11/F12，GUID 目录与显式策略属适配 |
| 备份/清理/截图 | ShadeBackupRestoreDialog、ShadeBackupRestoreService、FileManageSetting、Reset/Uninstall 对话框、ScreenshotPage | F10；整根快照、历史截图枚举/消息监听、重置时机确有实现 |
| 启动/身份/恢复 | GameLauncherPage/Service、InjectorHelper、Program、CustomInjectDialog | F1/F2/F4/F5/F12 与 R1；READY 等待、逐次同意、INI 回滚分开确认 |
| 设置/工具/网络 | General/Advanced/Integration/Toolbox、网络入口、校时/修复与既有诊断/DoH 阅读 | F7/F8/F9；集中布局、严格 ECH、模块作用域和页面校时单列 |
| 版本与交付 | HoYoShadeVersionService/Manifest、MainView 更新、Git 树及既有包记录 | D1/F7；源码、提交与 ZIP 分阶段取证 |

**排除与纠正**：包有 ImportedAt 且导入时赋值；插件绑定即校验 EXE；恢复保留旧根；双框架目标确有实现；截图目录有历史枚举和加载期消息监听；READY 是等待目标。上游注入沿用已提升 UI 的权限，RPC 单独负责安装。INIBuild 之后本地会读取生成文件，缺文件会直接抛出；探子提出的“完全没有产物存在性反馈”已排除。预设文件继续保留在旧包/会话，报告只描述可达性及继承缺口。

**覆盖边界**：上游 107 个文件并非全部逐行阅读；XAML 的命令扫描、探子完整阅读和主会话抽查分别记录。继承自 Starward 的图片查看/转换、一般账号功能、上游 Setup/更新分发及品牌改造属于本轮 Shade 对照范围之外。INIBuild/Sample.ini 的真实资源、ReShade 读写位置、实际发布资产形态、标准/提升权限、READY 后注入、游戏内另存/插件兼容性及各种网络环境均未执行。静态收敛仍保留运行时发现问题的可能性。

**后续顺序**：先明确 D1 的提交/包体候选范围；集中处理 F1/F2、F3 与 F11 的身份/预设连续性；F12 先取得实际配置来源证据，再决定受管字段与用户字段的合并规则；随后核对 F4/F5/F6，再按产品范围处理 F7–F10。R1 随后续真实运行授权核实权限前提。实际修复、构建、测试、推送及系统操作分别遵循授权。
