# HoYoShade-Hub 静态对照审计

日期：2026-10-30；本文件包含第三轮全能力复核，作为合并后的唯一发现清单；逐项覆盖见[能力台账](./capability-ledger.md)。范围：现有工作区实现、Git 交付范围及已有便携包证据。业务源码保持原样；全部测试、重新构建、应用启动、注入、组件安装、日志采集和系统操作均未执行。

## 结论与证据口径

静态清单已经闭合：228 个审阅条目全部分类（74 对应、96 差异、41 适配、17 本地增量），合并为 D1、F1–F25 共 26 项根因，其中 3 项 P1、16 项 P2、7 项 P3；R1 权限边界独立保留。条目计数包含跨入口重复根因及共享功能，只说明清单覆盖。现有实现的主要入口已接入，完整等价性与真实运行仍有下列缺口。四路全入口阅读、三路争议专项补核与状态复核结果均已回收；主会话回读关键源码、XAML 和 runtime 文本，纠正了原始探子的误报。实际行为均未运行复现。

- 上游：`DuolaD/HoYoShade-Hub`，HEAD/main `92fd08aa006e3da87526059f5bde162f08969d9e`；只读副本 `C:/Users/Muelsyse/.x-repo/github.com/DuolaD/HoYoShade-Hub`。该提交与原矩阵相同。
- 本地：首轮核对时 main/origin/main 均为 `421048c34dde1a1bf220c135c3d3544e90be2acf`。第二轮核对时 main 为 `b21856ded950def86e09a8ebc87f70efceda6aca`（首轮报告提交），origin/main 仍为 `421048c34dde1a1bf220c135c3d3544e90be2acf`，本地领先 1 个提交。下文行号对应审计时工作区；后续文档提交独立记录，不改变业务代码的交付状态。
- 包体：`build/Starward_1.0.0_x64.zip`，107892063 bytes、786 项。既有完整 x64 Release 构建与打包均 exit 0；`local-data/build/2026-10-29-release-repackage/package-summary.json` 记录参数副本一致、运行数据条目为零。包体取自包含未提交改动的工作区。
- 第三轮本地基线：main `17734047384726d0cf848e4f650a053d25ca1f5b`；origin/main 仍为 `421048c34dde1a1bf220c135c3d3544e90be2acf`。审计结束前 `git diff --binary -- src/` 与开始时基线逐字相同，九个 Shade 源码文件及根参数共十份内容逐字节相同；此前其他工作区改动全部保留。
- Runtime 参考：`DuolaD/HoYoShade` 当前可取得源码 `b0c9938ae3bf5c6738c2b195c99ab12cd25cdac8`；已读 inject_mod.cpp、LauncherResource/INIBuild.cpp、Sample.ini、FileList.txt、AddonWhitelist.txt。历史引用 `379a30319e7a7f8480b20d013d4ca30b23ce021b` 未取得，与当前参考分开记录；实际下载包内二进制与源码对应关系保持未验。
- 优先级：P1 为交付或核心使用链路缺口，P2 为能力/语义差异及有条件的状态风险，P3 为诊断、管理与体验粒度差异。主人已要求“在完成全部核查之后再进行功能的追加”；本报告关闭审计阶段，后续由主会话按依赖实施。测试、重新构建、推送及系统执行继续分开授权。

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

### F12 · P2 · 已有游戏 INI 缺少 DisabledAddons 等模板计算字段的更新

**本地证据**：`src/Starward/Features/Shade/ShadeService.cs:209-234` 运行会话根 INIBuild 后，已有游戏 INI 以旧文件为底，仅写 PresetPath、EffectSearchPaths、TextureSearchPaths、AddonPath、SavePath。`src/Starward/Features/Shade/ShadeIniFile.cs:11-37` 保留其他内容。

**Runtime 交叉核准**：HoYoShade `LauncherResource/INIBuild.cpp:200-370` 的无参流程读取 Sample.ini，替换 `{{ROOT_PATH}}` 和 `{{DISABLED_ADDONS}}`；后者来自 Addons 与 AddonWhitelist.txt。`LauncherResource/INIBuild.cpp:370-595` 的目标目录流程维护路径、字体与深度参数，并受 `HoYoShade_BypassEffectCheck=1` / `HoYoShade_BypassDepthCheck=1` 控制；该流程没有重新计算 DisabledAddons。`inject_mod.cpp` 调用目标目录维护，成功注入后也有 `perform_cleanup`。

**影响收紧**：当前游戏 INI 合并层确实漏掉新会话计算的 DisabledAddons，切换组件后的禁用清单可能继续沿用旧值。字体与深度字段存在 runtime 后续维护，撤回“全部必然永久失效”的泛化推断；ROOT_PATH 是模板占位符。后续实现须把受管字段规则放在一处，保留用户设置及 bypass 语义。实际 DLL 读写与加载结果保持未验。

### F13 · P2 · 单一安装路径缺少上游多客户端目录选择

上游 `src/HoYoShadeHub/Features/GameLauncher/GameLauncherSettingDialog.xaml.cs:1192-1308` 与 `GameInstallPathItemDialog.cs` 提供添加、选择、删除安装目录，并通过 AppConfig 的选中索引持久化。本地 `src/Starward/Features/GameLauncher/GameLauncherSettingDialog.xaml.cs:247,347,495` 仅一个 InstallPath。多副本选择缺少用户入口；F5 是将已选路径交给外部程序的独立问题。后续仍以 GameBiz 为持久化身份，复用同一所选目录来源。

### F14 · P2 · 第三方工具缺少注入命令及 DLL 路径导出

上游 `src/HoYoShadeHub/Features/GameLauncher/GameLauncherSettingDialog.xaml.cs:955-1159`、对应 XAML `642-935` 提供两框架注入命令与 ReShade64.dll 路径、四个复制按钮。本地启动设置仅有第三方工具路径；`src/Starward/Features/GameLauncher/GameLauncherService.cs:700-705` 在 Shade 联动时明确拒绝 CMD/第三方工具。现有失败清晰可见，缺口为外部集成所需的显式命令/路径工作流。

### F15 · P2 · 页面旧 profile 可能覆盖启动时提升后的预设引用

`src/Starward/Features/Shade/ShadeService.cs:35-49` 的 SaveProfile 整对象写回，`src/Starward/Features/Shade/ShadeService.cs:194-202` 启动时把 package/ 预设提升为 user/ 并保存；`src/Starward/Features/Shade/ShadePage.xaml.cs:119,245-250` 页面只在 Reload 读取 profile，保存时重建对象。存活页面持有旧快照时可覆回 package/。常规导航默认创建新实例，故限定为旧实例与启动写入交错的状态风险。后续以当前持久化引用作为保存基线，避免增设第二份同步状态。

### F16 · P2 · 更新候选按发布时间首条选择，非最大语义版本

`src/Starward/Features/Shade/ShadeInstallService.cs:15-49` 确实使用 NuGetVersion 解析/比较本地版本；原“3.10 与 3.9 词典比较”误报撤回。真实问题是 releases 先按 PublishedAt 排序，再 FirstOrDefault 匹配框架；新发布的旧版可挡住集合中的更高版本。手填非语义版本的本地包也被 continue 跳过。后续在匹配资产的候选集内按 NuGetVersion 选最大，无法比较的版本应显示明确状态。

### F17 · P2 · 下载缺少独立任务的暂停、继续与停止清理

`src/Starward/Features/Shade/ShadeNetworkService.cs` 已有续传元数据和部分文件，`src/Starward/Features/Shade/ShadePage.xaml.cs:146` 只取消当前操作，离页亦取消。上游下载页提供暂停/继续/停止并清理及批次进度。当前后续下载可继续同一部分文件，缺少显式持续任务状态与用户选择清理入口；下载按失败保留的现行约定仍有效。

### F18 · P3 · 框架安装来源、版本意图与管理粒度不足

`src/Starward/Features/Shade/ShadeService.cs:54-77` 导入时强制验证 runtime 和 FileList，版本仍手填、来源仅文件名；`src/Starward/Features/Shade/ShadeInstallService.cs:128-149,278-305` 支持多版本、包删除、效果移除及重置。真实差异为首次双框架安装需两轮、同版/降版缺意图提示、GUID 预设目录可读性、Shade 会话/下载/旧根缺分类占用和显式管理、只读/占用的逐项结果粒度。上游 `HoYoShadeDownloadView.xaml.cs:1078-1243` 文件名/release/资产对照可以作为来源展示参照；新增 sha 校验继续受明确边界排除。一般数据库备份和缓存清理已存在，整包 RemovePackage 可用，撤回“完全无法卸载”与“无数据库备份”。

### F19 · P3 · 诊断与网络状态缺少上游结构化字段及操作粒度

`src/Starward/Features/Shade/ShadeToolService.cs:87-150` 已有应用、系统、游戏、包、日志以及可选 trace；`src/Starward/Features/Shade/ShadePage.xaml.cs:290-304` 已有生成/复制/导出和网络/源延迟。上游 `src/HoYoShadeHub/Features/Toolbox/DiagnosticService.cs` 的 Hardware/Network 模型、`DiagnosticToolWindow.xaml.cs:812-1271`、`GeneralSetting.xaml.cs:191-337,583-589` 另有结构化硬件/IPv6/地区/ASN/代理、带宽测速、日志目录及限流专门提示。后续可补显式采集/复测；上游自动三级探测、DoH 救援与 ECH 回落受本地手选源/严格失败约束，保持排除。

### F20 · P3 · 启动器自更新偏好、源选择与状态展示不足

上游 `src/HoYoShadeHub/Features/Setting/AboutSetting.xaml.cs`、`src/HoYoShadeHub/Features/Update/UpdateWindow.xaml:116-128` 与 AppConfig 提供启动器 AutoCheckLauncherUpdateOnStartup、LauncherUpdateDownloadServer、源延迟及版本状态。本地 `src/Starward/Features/Setting/AboutSetting.xaml.cs:67-76` 手动更新存在，`src/Starward/Features/Update/UpdateService.cs:77` 保留 1h/6h 节流，缺对应可选控制。主进程下载/差量更新均存在；RPC 位置差异为适配。模块源与 F7 框架更新分别归属，后续复用统一根参数端点，保持品牌与现有更新校验。

### F21 · P3 · 首次欢迎缺少语言和网络预配置流程

上游 `src/HoYoShadeHub/Features/ViewHost/WelcomeView.xaml.cs` 的语言、代理、测速、DoH/ECH 预配置及进入 QuickSetup，与 OOBE 完成偏好在本地缺对应首次流程。本地 `src/Starward/Features/ViewHost/WelcomeWindow.xaml.cs` 数据目录/写权限/依赖提示已有，设置页语言与 Shade 网络/一键安装亦已有。需补首次引导关联与持久化完成状态，避免复制现有业务逻辑；问候动画属于视觉体验差异。

### F22 · P3 · 缺少默认停止视频背景的用户偏好

上游 `src/HoYoShadeHub/AppConfig.cs:484`、`src/HoYoShadeHub/Features/Background/BackgroundService.cs:165` 与 GeneralSetting 控制 DefaultDisableVideoBackgroundPlayback。本地 `src/Starward/Features/Background/BackgroundService.cs:261-265` 仅停止旧背景，缺新背景默认停止开关。后续接入现有 AppConfig 偏好与背景状态，保留当前默认体验的迁移规则。

### F23 · P2 · Setup 缺静默安装卸载及安装目录级进程筛选

上游 `src/HoYoShadeHub.Setup/Views/WindowBase.cs:13` 解析 /S，InstallWindow/UninstallWindow 有静默退出码路径，`src/HoYoShadeHub.Setup/Services/RegistryHelper.cs:21` 对应静默卸载；本地同名文件没有 SilentMode。上游 CheckProcessAsync(baseFolder) 按安装目录筛选，本地 `src/Starward.Setup/Views/WindowBase.cs` 只按 Starward 进程名处理，可能涉及其他便携副本。后续须将 /S、QuietUninstallString、退出码和目录筛选作为一个 Setup 契约实现；实际安装/卸载及进程终止仍需独立执行授权。

### F24 · P3 · 截图备份缺少跨目录一键汇总

上游 `src/HoYoShadeHub/Features/Screenshot/ScreenshotFolderManageDialog.xaml.cs:112-179` 提供全目录备份，本地同对话框只支持当前目录。图片查看/转换/HDR/自定义分辨率与目录监听已有，撤回大范围截图能力缺失。上游 ScreenshotPage 中 backupFolder 恒 null，不能以该变量作为功能证据；有效入口是管理对话框。

### F25 · P3 · 摄影工具、运行冲突提示与校时粒度差异

`src/Starward/Features/Shade/ShadeToolService.cs:26-85` 及 ShadePage 已有绑定/解绑/打开、config/cookies.json 修复、NTP/HTTP 查询/校时与页面级 300 秒自动任务。上游 `src/HoYoShadeHub/Features/Setting/IntegrationSetting.xaml` 有地区/开发者声明，`BlenderRepairToolWindow.xaml.cs` 有跨游戏逐项修复统计、可选校时间隔与准确时间显示，NTP/HTTP 可选端点更多。`src/Starward/Features/GameLauncher/GameLauncherService.cs:651-663` 的特殊启动模式早于普通运行检测；上游各分支具有特定插件检查，runtime 又会终止同名目标。后续明确展示对应运行冲突与 1001–1004 错误含义，并沿用根参数可选端点，禁止加入隐式服务器回落；实际进程及系统时间操作保持未执行。

## 权限与执行前提

**R1 · 权限匹配存在独立未验边界**：上游 `src/HoYoShadeHub/Program.cs:31-56` 默认通过 runas 重启 UI（rpc/playtime 分支另行处理），注入沿用 UI 权限；RPC 单独负责安装。本地 `src/Starward/Program.cs:22-34` 保持普通启动，`src/Starward/Features/Shade/ShadeLaunchService.cs:44-51` 以当前权限启动 inject。`src/Starward/Features/GameLauncher/GameLauncherService.cs:665-694` 在有效 installPath 分支直接执行，配置回退分支才设置 runas，故风险必须限定到实际分支。文件 ACL、目标权限及校时权限都未执行取证，保持 Starward 既有权限策略。

## 已定适配与误报纠正

- 品牌、GameBiz 身份、Starward 账号和 Hypergryph 能力保留；独立向导/设置工具页集中为 ShadePage 六分页。菜单缺同名页只说明布局，诊断、摄影绑定/解绑与修复入口实际存在。
- 手选下载源、严格 ECH、显式失败、标准显式代理与 DoH 互斥、模块级网络作用域继续生效。外置 curl、不可变多版本包、逐次启动同意、READY 等待及失败 INI 回滚均为既定设计。
- 恢复已校验 PackageId/预设/DLL；旧根完整改名是完整快照。绝对路径字符串保持原值，目录改名本身不会改写字符串。运行数据/旧根保留的管理差异归 F18，恢复选择归 F10。
- NuGetVersion 已存在；八提供者与源探测已存在；RemovePackage、数据库备份/7z/自动周期、一般缓存清理已存在；addon32 拒绝符合 x64，顶层 fx/fxh/addonfx 真实可导入。
- 双框架自动更新开关由 CallerMemberName 使用独立键，GetValue(AutoCheckFrameworkUpdateOnStartup) 的实参是默认值。Frame 默认不缓存，常规导航每次创建页面；语言 Bindings.Update 可完成本地导航刷新。旧 ImageViewWindow/ScreenshotPage2 无实际入口，活路径使用 v2。
- 协议处理内部有异常捕获、日志与 MessageBox，撤回“协议全部崩溃”。CLI 异常传播为两侧共有边界；外部实例启用 Shade 且缺本次同意时的明确失败单独说明。
- Runtime 已有目标目录 INI 维护及成功后的 perform_cleanup；ROOT_PATH 是模板 token，历史五键问题收紧为 F12 的实际传播缺口。当前参考源码与旧引用、实际资产对应关系分别记录。

## 覆盖、证据与后续实施

[228 项能力台账](./capability-ledger.md) 覆盖设置/持久化、安装/组件/预设/ReShade/备份、所有启动模式及退出恢复、截图/图形/时长、欢迎/更新/Setup/RPC 与品牌许可。之前将外围一概排除的口径已撤回；本地共有能力及既定边界也逐项记载。四份原表的错误结论经过三路专项与状态补核纠正，原始材料保留于 Git 忽略的 local-data/audit/2026-10-30-hoyoshade-capability-closure/。

清单检索、探子完整阅读、主会话关键文件/XAML/模板回读与运行证据分别记载。107 个文件及 31 个含命令/事件的 XAML 是第二轮检索范围，228 是第三轮审阅条目；均不能推导全部源码逐行阅读。当前无待分类条目；运行证据缺口明确列在台账口径与 R1，未以静态闭合声称实际兼容。

优先级清单：P1＝D1/F1/F3；P2＝F2/F4–F17/F23（16 项）；P3＝F18–F22/F24/F25（7 项）。后续负责人为主会话：先统一 GameBiz 路由/目录与预设持久化（F1/F2/F3/F5/F11/F13/F15），再处理受管 INI/启动参数/组件与更新（F4/F6/F7/F12/F14/F16），最后补备份、任务、网络和外围（F8/F9/F10/F17–F25）。D1 在实际逻辑变更集完成后分别取本地提交/远端/包体证据。主人已有核查后追加授权；本阶段业务源码保持原样，测试、重新构建、应用/注入/系统操作与推送未执行。
