# HoYoShade 全能力对照台账

日期：2026-10-30。对应[唯一审计报告](./report.md)，本台账记录覆盖与分类，不另设发现清单。Hub：`92fd08aa006e3da87526059f5bde162f08969d9e`；本地审计基线：`17734047384726d0cf848e4f650a053d25ca1f5b` 的现有工作区。

## 口径

- 按上游入口、选项、持久化及恢复/退出行为形成 228 个审阅条目；同一根因可能跨多行，条目数代表清单覆盖。O 54、I 71、L 35、P 67，加主会话交叉核准 C 1。
- 分类：**对应**＝现有可定位能力；**差异**＝静态确认的能力/语义缺口；**适配**＝保留 Starward 品牌、身份、布局、存储或明确网络约束；**增量**＝本地额外能力。分类计数：适配 41，对应 74，差异 96，增量 17。无待分类条目。
- 上游定位沿用其源目录：UI 位于 `src/HoYoShadeHub/`，Core 位于 `src/HoYoShadeHub.Core/`，RPC 位于 `src/HoYoShadeHub.RPC/`，Setup 位于 `src/HoYoShadeHub.Setup/`；同组同名路径按这些前缀解析。原始表中的“无对应页/键”已按跨入口追踪纠正，结论列为本台账有效口径。
- 四路入口清单和三路专项补核已回收，主会话回读关键源码及五份 runtime 文本；运行时样本来自 HoYoShade `b0c9938ae3bf5c6738c2b195c99ab12cd25cdac8`，与历史引用 `379a30319e7a7f8480b20d013d4ca30b23ce021b` 分开记录。
- 静态台账闭合保留运行证据边界：实际资产布局、权限、READY 后注入、ReShade 读写、摄影/游戏兼容、网络端点、安装恢复行为均未执行；源码/远端提交/现有 ZIP 各自独立。测试、构建、系统操作保持未执行。

## O · 设置、网络与工具（54 项）

本地定位范围：src/Starward/Features/Setting/；src/Starward/Features/Shade/ShadePage.xaml；ShadePage.xaml.cs；ShadeNetworkService.cs；ShadeToolService.cs；src/Starward/AppConfig.Setting.cs。行内进一步给出符号/调用或已确认缺口；具体根因的 file:line 在唯一报告。

| ID | 上游能力 | 上游定位/关键原文 | 分类 | 根因 | 已纠正的本地结论 |
| --- | --- | --- | --- | --- | --- |
| O001 | 导航集合 | `Features/Setting/SettingPage.xaml`：About(E946)/General(E81E)/FileManage(E8F1)/Integration(E72D)/Hotkey(EDA7)/Advanced(EA86)/sep/Toolbox(EC7A) | 适配 | — | 设置与工具集中在 ShadePage 六分页；菜单数量只反映布局。 |
| O002 | ItemInvoked 分支 | `SettingPage.xaml.cs:103` switch 含 `IntegrationSetting` | 适配 | — | ShadePage 的命令替代独立 IntegrationSetting 导航分支。 |
| O003 | 默认页 | `SettingPage.xaml.cs:34` `Navigate(typeof(AboutSetting))` | 对应 | — | 默认进入 AboutSetting。 |
| O004 | 语言消息生命周期 | 上游 `OnLoaded:130` UnregisterAll+Register、`OnUnloaded:140` | 对应 | — | Frame 默认禁用缓存，每次导航创建实例；现有语言注册生命周期可达，重载同实例属于独立未用场景。 |
| O005 | 语言选择 | xaml:21 `ComboBox_Language` + cs:388/427/437/451（`AppConfig.Language`） | 对应 | — | GeneralSetting 语言持久化已具备。 |
| O006 | 翻译帮助链接 | xaml:32 → `Scighost/HoYoShadeHub/blob/main/docs/Localization.md` | 适配 | — | 翻译链接沿用 Starward 品牌目标。 |
| O007 | 关闭窗口 Hide/Exit | xaml:47/52 Tag=MinimizeToSystemTray/ExitCompletely + cs:483/508/516（`AppConfig.CloseWindowOption`） | 对应 | — | 关闭至托盘/完全退出偏好已具备。 |
| O008 | `DefaultDisableVideoBackgroundPlayback` | xaml:64 + cs:86/91 写 AppConfig | 差异 | F22 | 缺少默认禁止视频背景的持久化开关。 |
| O009 | 网络段（地区/延迟/测速/系统代理） | xaml:71–145（`LocationText`、`WelcomeView_NetworkStatus` NetworkDelay/NetworkSpeed、`Button_RefreshNetworkStatus_Click` E72C、`SettingPage_SystemProxyStatus`）+ cs:191/194/197/200/203/217/321/583 | 差异 | F19 | Shade 有连通性/源延迟；地区、带宽与系统代理组合状态未齐。 |
| O010 | DoH/ECH 开关 | xaml:146 `EnableDoh`、:161 `DohProviders`、:199 `EnableEch`(IsEnabled=EnableDoh) + cs:97/116/135/141/157（`AppConfig.EnableDoh/EnableEch/DohProvider`） | 适配 | F9 | DoH/ECH 在 Shade/network.json 持久化，作用域固定为模块；双栈等能力另列。 |
| O011 | 视觉效果链接 ×2 | xaml:229/235 `ms-settings:easeofaccess-visualeffects` + cs:550 | 对应 | — | 系统视觉效果设置链接已具备。 |
| O012 | 账号切换开关 | — | 增量 | — | 保留 Starward 账号切换。 |
| O013 | URL Protocol | cs:58 `RegisterProtocol` / :62 `UnregisterProtocol` / :73 `CheckUrlProtocol` / :77 `QueryUriSupportAsync(new Uri("hoyoshadehub://"))` | 对应 | — | AdvancedSetting 与 UrlProtocolService 提供注册/删除/检测。 |
| O014 | 协议自测 | cs:93 `TestUrlProtocolAsync` | 对应 | — | starward://test 协议自测已具备。 |
| O015 | 后台 RPC | cs:114/121/125/129/133（`AppConfig.KeepRpcServerRunningInBackground`、`_rpcService.KeepRunningOnExited`） | 对应 | — | 后台 RPC 偏好与服务状态已具备。 |
| O016 | RPC 三态 | cs:143/147/157 `GetRpcServerInfoAsync(AddSeconds(3))` / :188/192 / :204/208 | 对应 | — | RPC 状态与拉起/关闭入口已具备。 |
| O017 | 可移动存储警告 | xaml `s:AppConfig.IsAppInRemovableStorage` | 对应 | — | 可移动存储警告已具备。 |
| O018 | Starward 协议检测 | cs:215/219 `Registry.ClassesRoot.OpenSubKey("starward")` → `URL Protocol`；:122/138/148/176 状态文本；xaml:29/30 | 差异 | F14 | 可选择外部 EXE，缺少上游协议注册状态检测及命令集成页。 |
| O019 | `UseStarwardLauncher` | xaml:43 ToggleSwitch + cs:158/165/194/199；:167 广播 `UseStarwardLauncherChangedMessage`，订阅方 `GameLauncherPage.xaml.cs:91/1178` | 适配 | F5 | ExternalStarward 按 GameBiz profile 保存；安装目录传递缺口单列。 |
| O020 | ExM Blender 插件路径 | cs:243/259/265/281/287/291/292（`AppConfig.GenshinBlenderPluginPath`/`ZZZBlenderPluginPath`）/ :305/316/324 校验 `client.exe` / :376 校验 `loader.exe` / :358/363 与 :429 置 null / :338/344 `Launcher.LaunchUriAsync` / :446 `ShowErrorDialogAsync`；xaml:61/65 区域限制与开发者声明、:69 `LocationText`、:82-121 原神块、:132-171 绝区零块 | 差异 | F25 | 插件绑定、解绑、打开与预期 EXE 校验都存在；地区提示/开发者声明与批量修复粒度有差异。 |
| O021 | DoH 提供者集 | `Core/Networking/DohService.cs`：`enum DohProvider{Cloudflare,Google,CleanBrowsing,OpenDns,Quad9,AdGuard,Aliyun,Tencent}`，`_providerEndpoints` 每项含 DohHost + DohEndpoint + BootstrapDnsServers（v4+v6 各 2） | 差异 | F9 | 八个提供者已具备；端点 bootstrap 地址缺失。 |
| O022 | DoH 解析路径 | `ConnectDohEndpointAsync` + `ResolveFallbackFamilyAddressesAsync`（主族失败回落另一族）；`_dohHttpClient` = SocketsHttpHandler{EnableMultipleHttp2Connections/Http3, AllowAutoRedirect=false, ConnectCallback} + `RequestVersionOrHigher` | 差异 | F9 | 标准 DoH 固定发 A 查询，缺少 AAAA 与端点自举。 |
| O023 | 提供者端点差异 | CleanBrowsing = `https://doh.cleanbrowsing.org/doh/security-filter` | 差异 | F9 | CleanBrowsing 使用 family-filter，上游为 security-filter。 |
| O024 | 缓存 | `_dnsCache`(DnsCacheItem{Addresses,ExpireAt})、`_echCache`(bool,ExpireAt)、`ClearDnsCache(bool flushSystemDnsCache=false):276`（`ipconfig /flushdns` 3000ms） | 差异 | F9 | 完整回读确认缺少上游 DNS/ECH TTL 缓存及显式清缓存功能。 |
| O025 | ECH | `EnableEch:128`、`DetectEchSupportAsync:932`、`EchFallbackHttpMessageHandler.cs:12`（:74 `CurlExecuteAsync`、:209 `ProcessStream` 临时文件封装） | 适配 | — | 用户选择 curl，严格 --ech hard，失败显式暴露。 |
| O026 | 延迟探测 | `DohService.TcpPingAsync:241`（10s TryConnect 443）；UI `GeneralSetting.xaml.cs:288/298`、`AboutSetting` 用 `CloudProxyManager.PingServerAsync:186` | 对应 | — | ShadePage 的 ProbeNetworkAsync/ProbeSourcesAsync 已有延迟与失败结果。 |
| O027 | 代理体系 | `CloudProxyManager.cs:13`（Cloudflare/Tencent/Alibaba 三组，:45 GetProxyUrl、:63 ApplyProxy、:78 GetAllProxiesForServer、:92 GetAutoSelectFallbackSequence(bool isLauncherUpdate)、:125 DownloadWithFallbackAsync）、`LauncherUpdateProxyManager.cs:9`（:35/:49/:62） | 适配 | — | 手选源、单显式代理；自动代理池/失败回落受现有严格失败约定排除。 |
| O028 | GitHub 限流识别 | `GitHubRateLimitHelper.cs` `IsRateLimitExceeded`（403/429/“rate limit”） | 差异 | F19 | 缺少 GitHub 限流专用分类/提示。 |
| O029 | 系统代理状态 | `GeneralSetting.xaml.cs:217/221` `HttpClient.DefaultProxy.GetProxy(new Uri("https://hoyosha.de/"))`；`NetworkSettingDialog.xaml.cs` 同 | 差异 | F19 | 缺少工具页系统代理状态展示；主界面启动提示仍存在。 |
| O030 | 网络测速 | `GeneralSetting.xaml.cs:321`（url 常量 :331）、`NetworkSettingDialog`：`https://speed.cloudflare.com/__down?bytes=102400`，`ResponseHeadersRead`，10s | 差异 | F19 | 缺少上游带宽测速命令。 |
| O031 | 地区获取 | `GeneralSetting.xaml.cs:583/589`、`IntegrationSetting.xaml.cs:76/82`、`NetworkSettingDialog`：`https://www.cloudflare.com/cdn-cgi/trace` 取 `loc=` | 差异 | F19 | trace 用于连通性探测，地区未结构化展示。 |
| O032 | NetworkSettingDialog 调用面 | `WelcomeView.xaml.cs:479`、`HoYoShadeDownloadView.xaml.cs:1863`、`ReShadeDownloadView.xaml.cs:1409`、`QuickSetupView.xaml.cs:304`；`EchSettingChangedMessage` 订阅 6 处（About:54、FileManage:253、HoYoShadeDownload:84、ReShadeDownload:62、QuickSetup:78、UpdateWindow:77） | 适配 | F21 | 网络选项集中在 ShadePage；首次欢迎页的预配置流程差异另列。 |
| O033 | 注册/删除流程 | `HotkeySetting.xaml.cs`：Editing→UnregisterHotkey、Deleted→DeleteHotkey、EditFinished→`RegisterHotkey(e.WindowHandle, e.HotkeyId, (HotKeyModifiers)e.fsModifiers, (VK)e.Key)`，ERROR_HOTKEY_ALREADY_REGISTERED 分支 | 对应 | — | 热键注册/删除/编辑流程同构。 |
| O034 | 主窗口热键 | `HotkeyManager.cs` `ShowMainWindow = new(nameof(AppConfig.ShowMainWindowHotkey), 44444, MOD_ALT, VK_H)` | 适配 | — | Starward 主窗口默认 Alt+S，上游 Alt+H。 |
| O035 | 注册时加 MOD_NOREPEAT / 持久化 | `RegisterHotkey` 加 MOD_NOREPEAT，成功时 `SetValue($"{mods}+{key}", ConfigSetting)`；`DeleteHotkey` 写 "0" | 对应 | — | MOD_NOREPEAT 与热键持久化具备。 |
| O036 | 截图热键 44445 | 无 | 增量 | — | 本地另有截图热键 44445；上游没有有效调用入口。 |
| O037 | 版本/预览版 | xaml `EnablePreviewRelease` + `SettingPage_JoinPreviewReleaseChannelTip` Flyout | 差异 | F20 | 启动器预览版偏好存在；说明与更新状态展示粒度有差异。 |
| O038 | 启动时自动检查更新 | xaml `AutoCheckLauncherUpdateOnStartup` ToggleSwitch | 差异 | F20 | 缺少启动器自动检查的独立持久化开关；Shade 开关另列 F7。 |
| O039 | 下载服务器选择 | `AboutSetting.xaml.cs` `DownloadServers` ObservableCollection、`SelectedDownloadServer` 写 `AppConfig.LauncherUpdateDownloadServer`、`UpdateDownloadServers`（AutoSelect(-1)/Cloudflare ECH/Cloudflare/Tencent/Alibaba）、`UpdateLatenciesAsync` 用 `CloudProxyManager.PingServerAsync`，≤600ms LimeGreen 否则 `#C57F0A`，超时 Red | 差异 | F20 | 缺少启动器更新源选择及对应延迟显示。 |
| O040 | 检查更新 | `CheckUpdateAsync` → `UpdateService.CheckUpdateAsync(true, serverIndex)`；命中限流用 `HoYoShadeDownloadView_StatusRateLimitExceeded`；`UpdateLauncherVersionHint` 用 `NuGetVersion` 比较 `AppConfig.LatestLauncherVersion` 与 `AppVersion`，置 `UpdateInfoText`/`IsUpdated` | 差异 | F20 | 手动检查存在；版本提示/限流/源选择差异保留。 |
| O041 | 诊断入口 | `AboutSetting.xaml.cs:410` `new DiagnosticToolWindow().ShowWindow(...)`；xaml `AboutSetting_ExportDiagnosticInfo` + `OpenDiagnosticToolCommand`(E9F9) | 对应 | — | ShadePage 提供生成、复制、导出诊断入口，撤回整项缺失。 |
| O042 | 相关链接 5 条 | DuolaD 主页/issues/releases/user-agreement/hoyosha.de | 适配 | — | 相关链接沿用 Starward 品牌与隐私文档。 |
| O043 | 工具项集合 | `ToolboxSetting.xaml.cs:27/29/31` ImageViewWindow2(`\xE91B`)、`:36` BlenderRepairToolWindow(`\xE90F`)、`:41` DiagnosticToolWindow(`\xE9F9`)；`:81/85/89/93` 全部 `ShowWindow` | 对应 | — | ShadePage 提供诊断与摄影修复；原 Toolbox 保留抽卡工具。 |
| O044 | 诊断报告模型 | `DiagnosticService.cs` `DiagnosticReport{Timestamp,Hardware,System,Launcher,Network,Games,RecentLogSnippets}`；`NetworkDiagnosticInfo` 含 Ipv4/Ipv6/Masked*/Country/Region/City/Asn/CloudflareColo/HasSystemProxy/LauncherDoh*/DirectConnection*/DohEchRescue*/DiagnosisConclusion；`HardwareDiagnosticInfo` 含内存条/磁盘/显示器/声卡/网卡/WebView2/DPI | 差异 | F19 | 现有应用/系统/游戏/包/日志字段已具备，硬件及网络结构化字段较少。 |
| O045 | 脱敏 | `ExportZipAsync` 用 `Sanitize(string?)`、`MaskIpAddress`、`FormatCountry`、`FormatAsn` | 差异 | F8 | 仅代理凭据处理；诊断 ZIP 原样复制完整日志。 |
| O046 | IP 掩码开关 | `DiagnosticToolWindow.xaml:209 Toggle_MaskIp`、`:825 Button_ToggleIpMask_Click`、cs:1027/1100/1172 | 差异 | F8 | 缺少导出前结构化 IP 掩码开关；上游日志本身也没有全面 IP 过滤。 |
| O047 | DoH/ECH 救援复测 | `DiagnosticToolWindow.xaml:834/843/845/853/867`；cs:1184 `Button_RetestNetwork_Click`、:1209、:1230 `RetestWithDohInternalAsync`、:1271 `UpdateDohLatenciesAsync`；`DiagnosticService.ExecuteDohEchRescueAsync` | 适配 | F19 | 手选网络复测可沿用；上游自动三级救援与 ECH 回落受严格失败边界约束。 |
| O048 | 复制报告/打开日志目录/刷新 | cs:812 `ClipboardHelper.SetText`、:878 `Button_OpenLogFolder_Click`、:895 `Button_Refresh_Click` | 差异 | F19 | 复制/导出/重新生成已有；缺少独立日志目录与分层网络复测 UI。 |
| O049 | 网络采集分层 | `TryTier1CloudflareMetaAsync` → `TryTier2IcanhazipAndIpApiAsync` → `TryTier3CloudflareTraceAsync`，`DetectIpv6Async`、`QueryIpv6LocationAsync` | 差异 | F19 | 当前单 trace 端点，缺少 IPv6、地理及 ASN 等结构化采集。 |
| O050 | NTP | `NtpTimeSyncService.cs` `NtpServers` 7 项（time.windows.com / ntp.aliyun.com / ntp.ntsc.ac.cn / ntp.tencent.com / ntp.sjtu.edu.cn / cn.pool.ntp.org / ntp.cnnic.cn）；`GetNetworkTimeAsync` 5000ms、`ntpData[0]=0x1B`、优先 IPv4 再 IPv6、读 40/44 偏移、1900 基准；`SyncSystemTimeAsync` 失败抛 `InvalidOperationException("Failed to set system time. Please run as administrator.")` | 差异 | F25 | NTP 查询/校时已具备；当前单根配置端点，上游七端点可选。 |
| O051 | HTTP 校时 | `HttpTimeSyncService.cs` `TraceEndpoints` 3 项（cloudflare.com / wto.org / canva.cn `/cdn-cgi/trace`），`GetNetworkTimeWithFallbackAsync`/`SyncSystemTimeWithFallbackAsync` 逐端点回落，全失败抛 `InvalidOperationException("Failed to get time from all trace endpoints")` | 差异 | F25 | HTTP 查询/校时已具备；当前单根配置端点，上游三端点。 |
| O052 | 自动校时 | `BlenderRepairToolWindow.xaml.cs` `CheckBox_AutoSync` + `NumberBox_SyncInterval`(分钟) + DispatcherTimer，窗口级；另有 1s 本地时间/准确时间双计时器，`RefreshAccurateTimeAsync` 固定 `https://www.wto.org/cdn-cgi/trace`(10s) 外推 | 差异 | F25 | 页面级 300 秒自动校时已具备；缺少可选间隔与准确时间外推显示。 |
| O053 | 摄影修复 | `BlenderRepairToolWindow` `Button_ResetClientTarget_Click`：`AppConfig.ClearCache()` → 读两个插件路径 → ContentDialog 复选原神/绝区零 → 删 `<pluginPath>/config`；`Button_FixLoginError_Click` 删 `<pluginPath>/cookies.json`；分级 InfoBar（`_NoConfigFileFound`/`_PartialSuccessDeleted/NotFound/Failed`/`_AllFailedMessage`）；`enum FileDeleteResult{Success,NotFound,Failed}` | 差异 | F25 | config/cookies.json 显式修复具备；缺跨游戏批量与逐项统计。 |
| O054 | 工具项图标与语言刷新 | 上游 `OnLanguageChanged` 重建 ToolboxItems | 对应 | — | Bindings.Update 与新页面实例足以更新本地语言，图标重建方式属于实现细节。 |

## I · 安装、内容、备份与预设（71 项）

本地定位范围：src/Starward/Features/Shade/ShadeService.cs；ShadeInstallService.cs；ShadePage.xaml.cs；ShadeModels.cs；ShadeNetworkService.cs；src/Starward/Features/Setting/FileManageSetting.xaml.cs；src/Starward/Features/Database/DatabaseService.cs。行内进一步给出符号/调用或已确认缺口；具体根因的 file:line 在唯一报告。

| ID | 上游能力 | 上游定位/关键原文 | 分类 | 根因 | 已纠正的本地结论 |
| --- | --- | --- | --- | --- | --- |
| I001 | 安装落点结构 | `HoYoShadeDownloadView.xaml.cs:659-891` `DownloadShadeVariantAsync` → `UserDataFolder/<folderName>` 固定目录 | 适配 | — | 不可变 GUID 包，多版本共存，profile 引用唯一包。 |
| I002 | 双框架一次装 | `HoYoShadeDownloadView.xaml.cs:549-657` `DownloadAsync` 依次 HoYoShade→OpenHoYoShade | 差异 | F18 | 首次双框架安装需两轮；组件可同时操作两个已安装框架。 |
| I003 | 一键安装 | `QuickSetupView.xaml.cs:352-425` `StartInstallAsync`、`:486-622` `InstallFrameworkAsync`、`:623-717` `InstallReShadeShadersAsync`(InstallMode=0) | 差异 | F6、F11 | 一键入口已具备；组件选择及旧预设继承差异单列。 |
| I004 | 本地 ZIP 校验 | `HoYoShadeDownloadView.xaml.cs:1078-1267` `ValidateLocalPackageAsync` 六步（文件名判型→版本≥3→必须在 releases→资产匹配→`CalculateSHA256Async`→`.sha256` 资产比对，缺 sha 硬失败） | 差异 | F18 | 结构与 presence 清单校验存在；版本手填，未做上游文件名/release 对照；sha 检查受明确边界排除。 |
| I005 | 降级/同版本拦截 | `:1793-1816` `CanInstallVersion`（全新 >0，更新 >=0）、`:1736-1791` `CompareVersions`(NuGetVersion) | 差异 | F18 | 多版本结构允许同版/降版共存；缺少版本意图提示。 |
| I006 | 安装版本清单 | `HoYoShadeVersionManifest.cs` + `HoYoShadeVersionService.cs` `UpdateHoYoShadeVersionAsync`（version/installed_at/source/files/sha256） | 对应 | — | package.json 保存包身份、框架、版本、来源和组件文件归属。 |
| I007 | 安装后 INIBuild | `:1453-1489` `RunIniBuildAsync`（无超时/无重定向/查退出码）、`ResetReShadeIniDialog.xaml.cs:37-108` | 对应 | — | RunIniBuilder 检查退出码、超时及生成文件读取。 |
| I008 | 安装源标注 | `:1818-1840` `SaveVersionInfoAfterInstallAsync`（`github_release`/`local_import`+sha） | 差异 | F18 | 本地导入仅记录文件名，在线下载缺少完整 release/资产来源展示。 |
| I009 | 最低主版本/排除版本 | `:42-50`、`:510-530` `IsVersionV3OrAbove`、`HoYoShadeUpdateService` `HiddenIncompatibleVersionTags` | 对应 | — | 根参数定义最低主版本与排除版本。 |
| I010 | 安装完成通知 | `:1649-1705` `CheckInstallationStatus` + `HoYoShadeInstallationChangedMessage` | 对应 | — | ReloadPackages 与状态更新提供完成结果。 |
| I011 | 下载源选项 | 五项含「自动选择 -1」：`HoYoShadeDownloadView.xaml.cs:130-145`、`QuickSetupView.xaml.cs:248-262`、`FileManageSetting.xaml.cs:75-93`、`ReShadeDownloadView.xaml.cs:114-129` | 适配 | — | 根参数四个手选下载源，保留严格失败。 |
| I012 | 源持久化 | `AppConfig.cs:894-897` `HoYoShadeFrameworkDownloadServer_V2` | 对应 | — | network.json 保存当前模块下载源。 |
| I013 | 自动多源回退+代理池 | `CloudProxyManager.GetAutoSelectFallbackSequence(false)`/`GetAllProxiesForServer` 随机序：`HoYoShadeDownloadView.xaml.cs:659-891`、`ReShadePackageService.cs` `FetchStreamWithFallbackAsync` | 适配 | — | 自动多源回落与代理池保持排除。 |
| I014 | 断点续传 | `HoYoShadeInstallService.cs:44-` Range/ContentRange、`:1308` `CurlDownloadAsync` `-C -` | 对应 | — | Range/If-Range、ETag/Last-Modified、起点/长度检查与 URL 变化隔离均存在。 |
| I015 | 暂停/继续 | `:893-911` `PauseResume` | 差异 | F17 | 取消保留部分下载并支持后续续传；缺少独立暂停/继续任务状态。 |
| I016 | 停止并清理半成品 | `:912-946` `Stop` 删 `*_Install.zip` | 差异 | F17 | 缺少停止并删除指定半成品的显式入口。 |
| I017 | 进度/速度 | State 1/2/3 + `DownloadSpeedBytesPerSec` + `CurrentFile/TotalFiles`（`HoYoShadeInstallController.cs`、`HoYoShadeInstallService.cs:591-675`） | 差异 | F17 | 字节进度/速度已有；缺少批次文件序号与持续任务列表。 |
| I018 | 限流专门文案 | `HoYoShadeDownloadView_StatusRateLimitExceeded`（`:440-497`、`FileManageSetting.xaml.cs:1483-1543`） | 差异 | F19 | HTTP 失败清晰暴露；限流专门文案缺失。 |
| I019 | ECH 失败处理 | `HoYoShadeInstallService.cs:90` `curlSuccess=false` → 回退标准 TLS | 适配 | — | ECH 硬失败与外置 curl 选择为既定约束。 |
| I020 | 权限前提 | `Program.cs:31-56` runas 重启 UI、`:1586-1614` `EnsureRpcServerRunningAsync`（runas rpc） | 差异 | R1 | 普通 UI 启动当前权限注入器；权限匹配保持运行未验。 |
| I021 | 安装目标三态 | `ReShadeDownloadView.xaml.cs:221-250` HoYoShadeOnly/OpenOnly/Both | 适配 | F18 | 当前/双框架组件目标具备；双框架要求各有既有包。 |
| I022 | 安装模式三态 | `:253-260` All/EssentialOnly/Custom；`HoYoShadeInstallController.cs:102` switch（0=全部 effect+仅 Enabled addon；1=`!Modifiable\&#124;\&#124;Selected` 且 **0 addon**；2=按名字） | 差异 | F6 | Basic 对效果/Addon 共用 required 或 enabled；All 按 URL，区别于上游 Addon 规则。 |
| I023 | 自定义选择粒度 | `ReShadeCustomSelectionDialog.xaml.cs:22-23,110-119` 包级名字集合 | 对应 | — | 包级选择、效果文件级 Selected/Denied 过滤已具备。 |
| I024 | 逐项失败策略 | `HoYoShadeInstallService.cs:591-675` Success/Failed/Skipped 计数，仅全失败 State 4；`:716-917`/`:918-` 单包失败继续 | 适配 | — | 所选目标批次显式失败且发布前完成下载；前一框架成功发布须保留并报告。 |
| I025 | 清单抓取容错 | `:1184` `FetchEffectPackagesAsync`/`:1249` `FetchAddonsAsync` 吞异常返回空列表 | 适配 | — | 目录清单抓取失败直接暴露，沿用严格失败。 |
| I026 | 搜索路径写入 | `:1123-1183` `WriteSearchPaths`（仅 INI 不存在时新建，写 Effect/TextureSearchPaths + `[INPUT] KeyOverlay=36,0,0,0`；存在则完全不改） | 差异 | F12 | 五个路径键合并已有；DisabledAddons 的模板传播缺口已由 runtime 交叉核准。 |
| I027 | Addon 二进制解析 | `:918-1050` `.addon64`→`.addon32`→唯一 `.addon`→路径含 x64/64；固定改名 `.addon64`；**同包顶层 .fx/.addonfx 装 Shaders** | 对应 | — | 支持唯一 addon64/通用 addon/x64 匹配及顶层 fx/fxh/addonfx；addon32 拒绝符合 x64 目标。 |
| I028 | 效果文件级过滤 | `:716-917` `DenyEffectFiles` + `Selected==null` 删未选 | 对应 | — | SelectedEffects/DeniedEffects 参与派生安装。 |
| I029 | 本地资源导入 | `ReShadeDownloadView.xaml.cs:931-1155`（结构 ⊆{Shaders,Textures,Addons} 且**必须同时含 Shaders+Textures**）、`:1157-1340` 目录版 | 对应 | — | 本地 Shaders/Textures/Addons 目录或 ZIP 导入存在。 |
| I030 | 效果移除 | `UninstallShadersDialog.xaml.cs:148-223`（删内容、两步确认、`SetAttributes Normal`、保留目录、不动 Presets/INI） | 对应 | — | 移除效果派生新包并维护 presence 清单。 |
| I031 | 组件级替换/共用检测 | 上游无组件概念（文件级覆盖） | 增量 | — | 组件替换维护文件归属并拒绝共享冲突，保留不可变原包。 |
| I032 | 版本查询 | 无独立入口（`Core/ReShade` 仅 IniParser/Models/PackageService；`ReShadeDownloadView` 只装 shaders） | 增量 | — | ReShade release 查询独立具备。 |
| I033 | DLL 下载 | 无对应 | 增量 | — | 下载后用已有归档库抽取 DLL，保持安装器未执行。 |
| I034 | 本地 DLL 选择/恢复 | 无对应 | 增量 | — | 本地 DLL 导入和管理存储已具备。 |
| I035 | ReShade 版本展示 | `FileManageSetting.xaml.cs:1215-1247` 传 `ReShadeVersion` 进备份 manifest | 对应 | — | GetPackageStatus 读取 DLL ProductVersion。 |
| I036 | 自动检查开关 | UI 三开关（`FileManageSetting.xaml.cs:143-175`）但 `AppConfig.cs:867-883` 两个 getter 均读 `AutoCheckFrameworkUpdateOnStartup` → 实际一个键 | 差异 | F7 | 单 CheckUpdatesOnOpen；上游两框架独立键，以 CallerMemberName 取键。 |
| I037 | 预览通道持久化 | `AppConfig.cs:849-856` `EnableHoYoShadePreviewChannel`（`FileManageSetting.xaml.cs:132-141`） | 差异 | F7 | ShowPreview 为页面字段，缺持久化及启动更新接线。 |
| I038 | 更新提示 UI | `FileManageSetting.xaml.cs:1483-1543` → `UpdateWindow`（`DisableAutoUpdate`、changelog、release time、PackageUrl） | 差异 | F7 | 一次 toast 已具备；更新日志/发布时间/联动下载展示不足。 |
| I039 | 版本比较 | `HoYoShadeUpdateService` `CompareVersions`（NuGetVersion，回退逐段 int） | 差异 | F16 | NuGetVersion 比较真实存在；候选按 PublishedAt 首条，尚未按最大语义版本选择。 |
| I040 | 分框架检查 | 两框架各自 manifest | 对应 | — | GetAvailableUpdatesAsync 分框架检查，撤回单框架遗漏。 |
| I041 | 变更日志/发布时间 | `FetchFrameworkChangelogMarkdownAsync`/`FetchFrameworkReleaseTimeAsync` | 差异 | F7 | 缺框架 changelog 与发布时间展示。 |
| I042 | 手动查在线版本 | `HoYoShadeDownloadView.xaml.cs:440-497` `LoadVersionsAsync` | 对应 | — | RefreshReleasesAsync 手动查询已具备。 |
| I043 | 整框架卸载 | `FileManageSetting.xaml.cs:894-935`/`:994-1035` → `UninstallShadeDialog.xaml.cs:155-235`（两步确认、逐文件 `SetAttributes Normal`、百分比进度、可取消、失败仅 warning、清 manifest） | 差异 | F18 | RemovePackage 已具备且拒绝仍被 profile 引用的包；缺少整框架批量入口。 |
| I044 | 只卸 shaders | `:936-993`/`:1036-1081` → `UninstallShadersDialog` | 对应 | — | RemoveEffectsAsync 按包派生移除全部 shader/texture/addon。 |
| I045 | 重置 INI | `:1094-1123`/`:1124-1153` → `ResetReShadeIniDialog.xaml.cs:37-108`（跑 INIBuild，无超时、不查退出码） | 适配 | F12 | 重置仅删会话 INI，下次启动重新生成；游戏 INI 保留。 |
| I046 | 自定义注入 | `:1154-1186`/`:1187-1214` + `CustomInjectDialog` + `:1281-` `StartShaderInjectorAsync`（`inject.exe <进程名>`，`CreateNoWindow=false`，错误码映射） | 对应 | — | CustomProcess 目标持久化、READY 等待/超时和失败回滚已具备。 |
| I047 | 卸载后版本清理 | `ClearHoYoShadeVersionAsync` | 对应 | — | 删除包目录即删除其版本记录，撤回无法回到未安装状态。 |
| I048 | 只读/占用文件 | `UninstallShadeDialog.xaml.cs:191`、`UninstallShadersDialog.xaml.cs:191` `SetAttributes Normal` | 差异 | F18 | 只读/占用失败会暴露；缺少上游属性归一与逐项删除报告。 |
| I049 | 备份选择项 | `ShadeBackupRestoreDialog.xaml.cs:122-173`（Presets/ReShadeIni 默认开、Shaders/Screenshots 默认关、至少一项） | 差异 | F10 | 当前整树备份，缺按内容选择。 |
| I050 | 备份格式 | `ShadeBackupRestoreService.cs:148-302` zip/7z（`SharpSevenZipCompressor`） | 差异 | F10 | 当前 ZIP，缺 7z 互通。 |
| I051 | 备份 manifest | `:95-` `ShadeBackupManifest`（manifest_version/source_framework/framework_version/reshade_version/created_at/includes_*/preset_count） | 差异 | F10 | 缺 manifest/预览与上游备份格式兼容。 |
| I052 | 目标位置约束 | staging `%TEMP%/HYS_BackupStaging_<guid>` | 对应 | — | 导出目标必须位于管理根之外。 |
| I053 | 恢复校验 | `:303-398` `InspectBackupPackageAsync`（manifest 优先，否则条目推断，全无 → 无效包） | 对应 | — | 逐包 ValidateRuntime 及 ValidateRestoredProfile 校验包、预设、DLL；撤回缺包校验。 |
| I054 | 恢复冲突策略 | `:16-36` SeparateFolder/Skip/Overwrite（对话框 `:345-352`） | 差异 | F10 | 全树替换并禁用恢复 profile；缺预设冲突合并/跳过/选择恢复。 |
| I055 | 恢复前安全快照 | `:399-435` `CreateAutoSnapshotAsync`（`Backup/AutoSnapshots/<name>_AutoSnapshot_yyyyMMdd_HHmmss.7z`，仅 Presets+INI，默认开） | 对应 | — | 旧根完整改名保留，失败回滚；这是完整安全快照。 |
| I056 | 根级 INI 归并/截图目录名 | `:436-` 恢复时根级 `*.ini` 归入预设、截图目录沿用已有名 | 差异 | F10 | 上游固定根归并与本地多版本/会话布局不同；上游 ReShade.ini 恢复存在显式跳过分支。 |
| I057 | 游戏 INI 备份/恢复 | **无对应**（`WriteSearchPaths` 从不备份） | 增量 | — | 游戏目录 INI 独立备份/恢复存在，原不存在可恢复为空缺。 |
| I058 | 数据库备份 | `FileManageSetting.xaml.cs:448-478` `BackupDatabaseAsync`（.7z + `LastBackupDatabase`） | 对应 | — | FileManageSetting/DatabaseService 已有数据库备份、7z、最近备份与自动周期，撤回缺失。 |
| I059 | 占用统计/缓存清理 | `:622-` `UpdateHoYoShadeSizeAsync`、`:1860-` `ClearCacheAsync`（不删 log） | 差异 | F18 | 一般缓存清理已有；Shade 包状态存在，缺会话/下载/旧根分类占用及显式清理入口。 |
| I060 | 策略选择 | `PresetsHandlingDialog.cs:9-137`（`enum PresetsHandlingOption{KeepExisting=1,Overwrite=0,SeparateFolder=2}`，默认 SeparateFolder `:34`，重入返回 cancelled `:22`） | 对应 | — | Versioned/Keep/Replace 显式选择已具备。 |
| I061 | 触发条件 | `IsUpdateMode` 无条件弹 / 目标 Presets 存在才弹（`HoYoShadeDownloadView.xaml.cs:659-891`、`:1289-1450`） | 适配 | — | 策略常驻选择；上游按场景弹框默认值方式不同。 |
| I062 | SeparateFolder 落点 | `Presets/<SanitizeFolderName(versionTag)>`（`HoYoShadeInstallService.cs:44-`、`:561-590`） | 差异 | F18 | Versioned 的 incoming 使用 GUID 子目录；首次导入也移动，目录可读性较弱。 |
| I063 | KeepExisting 语义 | 删包内 Presets + 阻止写入 + 装完删快照外新增（`:44-`、`HoYoShadeDownloadView.xaml.cs:1515-1584`） | 适配 | — | Keep 保留旧树；其同名处理以本地既有合约为准。 |
| I064 | 一键安装预设继承 | `QuickSetupView.xaml.cs:486-622` 固定 SeparateFolder/Overwrite | 差异 | F11 | QuickSetup previous=null；普通安装可传跨框架 SelectedPackage，继承来源需统一按框架。 |
| I065 | 游戏内另存预设 | 无会话副本机制（直写 `Presets`） | 差异 | F3 | 退出仅回写 Starward.ini；另存和切换预设缺少持久会话回收。 |
| I066 | 预设导入/编辑 | 无（预设随包） | 对应 | F3 | 用户导入/可编辑副本存在；另存发现与恢复单列。 |
| I067 | 预设列表来源 | 固定框架目录 `Presets` | 差异 | F3 | 当前列表只扫描包和 per-biz 用户树，旧会话中新增预设不可达。 |
| I068 | DoH 实现 | `DohService.CreateSocketsHttpHandler`/`SetProviderByUrl`（文件未读） | 差异 | F9 | 仅 A 查询，缺双栈、bootstrap 及 TTL 缓存。 |
| I069 | DoH 预置列表 | `NetworkSettingDialog`（未读） | 差异 | F9 | 八提供者都有；CleanBrowsing 过滤类型有语义差异。 |
| I070 | curl 定位 | 固定 `AppContext.BaseDirectory/curl.exe`（`HoYoShadeInstallService.cs:1308-`） | 适配 | — | 用户选择 curl 路径，存在性验证，保持外置。 |
| I071 | 代理/DoH 互斥 | 无显式互斥（`EnableEch` 时全局 DoH） | 适配 | — | 标准显式代理/DoH 互斥，ECH curl 可同时接收。 |

## L · 启动与状态生命周期（35 项）

本地定位范围：src/Starward/Features/Shade/ShadeService.cs；ShadeLaunchService.cs；ShadeModels.cs；src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs；GameLauncherService.cs；src/Starward/Features/UrlProtocol/UrlProtocolService.cs。行内进一步给出符号/调用或已确认缺口；具体根因的 file:line 在唯一报告。

| ID | 上游能力 | 上游定位/关键原文 | 分类 | 根因 | 已纠正的本地结论 |
| --- | --- | --- | --- | --- | --- |
| L001 | Game（着色器+游戏） | `GameLauncherPage.xaml.cs:1492-1509,1645-1737` | 差异 | F4 | 普通游戏联动可达；DX12 参数和作用域有差异。 |
| L002 | InjectorOnly | `:1472-1490,1511-1557` | 差异 | F25 | InjectorOnly 提前于普通运行检测；READY 表示等待目标，runtime 会终止同名目标。 |
| L003 | CustomProcess | 无对应 | 对应 | — | 自定义进程名持久化、验证与等待目标链路存在。 |
| L004 | Photography（着色器+摄影） | `:1351-1451`（不写游戏 INI） | 差异 | F5、F25 | 摄影启动与实际游戏 PID 分离已有；插件实际启动目录与本地所选目录一致性待运行取证。 |
| L005 | PhotographyOnly | `:1458-1470` 立即 toast | 适配 | F25 | 摄影-only 无 shader session，随后检测游戏；进程不存在会在根配置超时后暴露。 |
| L006 | ExternalStarward | `:1739-1841` + `:1843-1858` 带 `install_path` | 差异 | F5 | 外部 Starward 仅传 biz，缺 install_path；目标若启用 Shade 且未获同意会明确失败。 |
| L007 | 协议 `starward://startgame` | 同格式生成 | 对应 | — | 协议 startgame 有 try/catch、日志及 MessageBox；撤回异常逃逸和协议全部崩溃。 |
| L008 | 运行中检测 | `:325-334`；Case1/4 由按钮态保证 | 差异 | F25 | 三种特殊模式早于普通游戏运行检测；上游各模式检查也不同，须显式向用户交代冲突处置。 |
| L009 | 权限 | `src/HoYoShadeHub/Program.cs:31-58` 启动即自提权 | 差异 | R1 | 传入有效 installPath 走无 runas 路径；配置回退路径才 runas，权限风险限定于对应条件。 |
| L010 | 第三方工具/CMD | `:428-433` 允许 CMD 中转 | 差异 | F14 | CMD/第三方工具的 Shade 联动会明确拒绝；缺少上游四条命令/路径导出。 |
| L011 | DX12 | `:419-422` `-use-d3d12`、`:979-1058` 配置驱动可见性 | 差异 | F4 | 当前只在 Shade 普通模式加 -force-d3d12，缺 launcher 级 DX12 配置/参考说明。 |
| L012 | 本地区服/内测服路由 | 无此概念 | 差异 | F1 | IsLocalOnly 提前返回及 GameBiz 普通重载尚未接 Shade。 |
| L013 | beta 客户端 | — | 差异 | F1、F2 | 摄影 beta 拒绝为显式规则；一般 Shade 本地区服及可执行映射缺口单列。 |
| L014 | profile 存储 | 本地新增 | 对应 | — | profiles/<GameBiz>.json 为单一持久化 profile。 |
| L015 | 保存并发 | 竞态 | 差异 | F15 | SaveProfile 整对象保存，页面旧快照可能覆盖启动时 package→user 提升后的引用。 |
| L016 | package→user 提升 | 差异 | 对应 | F15 | package→user 提升真实存在；与旧页面保存的协调缺口单列。 |
| L017 | 预设回写 | **差异** | 差异 | F3 | SaveSessionPreset 只回写固定 Starward.ini。 |
| L018 | 编辑冲突检测 | 差异 | 对应 | F3 | 时间戳冲突会保留会话并记录错误；用户可见恢复/重试缺口归 F3。 |
| L019 | 预设策略 | 差异 | 差异 | F11 | 一键入口忽略旧包；显式策略选择已有。 |
| L020 | 预设目录布局 | 差异 | 适配 | F18 | GUID 版本目录与独立用户预设保留，目录可读性差异单列。 |
| L021 | 每次启动全量复制 | 差异 | 适配 | F18 | 每次全量复制独立会话，有意保留运行时写入隔离；占用管理缺口单列。 |
| L022 | 会话清理 | **缺口** | 差异 | F18 | 会话长期保留，缺用户可控清理/空间分类。 |
| L023 | 截图目录 | 差异 | 对应 | — | 历史会话 ScreenShot/Screenshots 枚举与新目录消息已接 ScreenshotPage。 |
| L024 | 会话预设保留 | 差异 | 差异 | F3 | 会话文件存在磁盘；无目标/观察失败/应用提前退出时缺少持久映射恢复。 |
| L025 | 游戏目录 INI 写入 | **差异** | 差异 | F12 | 游戏 INI 合并层只写五键，DisabledAddons 未更新。 |
| L026 | 双事实源 | 差异 | 差异 | F12 | runtime 模板及游戏 INI 两层；上游目标 INIBuild 会维护字体/深度，收紧旧风险。 |
| L027 | 游戏 INI 备份/恢复 | 差异 | 对应 | — | 游戏 INI 的历史记录及恢复前新备份存在；实际恢复须用户确认。 |
| L028 | 游戏目录残留清理 | **缺口** | 适配 | — | inject_mod.cpp 成功注入后 perform_cleanup 负责其自身残留清理；本地只承诺 INI 回滚。 |
| L029 | 管理目录备份 | 差异 | 差异 | F10 | 管理根整树 ZIP 已有；选择工作流差异归 F10。 |
| L030 | 恢复 | 差异 | 对应 | — | 全树旧根保留及恢复关闭 profile 已有，撤回完全无安全快照。 |
| L031 | 恢复后 runtime | 差异 | 差异 | F3、F12 | 改名后旧绝对路径仍指原字符串；会话重建与游戏配置重接需显式恢复，不能声称路径自动跟随改名。 |
| L032 | 页面卸载即取消 | 差异 | 适配 | — | 离页取消 active token，部分下载保留可续传。 |
| L033 | 应用退出 | **缺口** | 差异 | F3 | 应用终止中止内存观察器，下一次缺持久 session 恢复。 |
| L034 | 多游戏同时 | 本地优势 | 对应 | — | 每 GameBiz 独立会话及用户预设，可同时存在。 |
| L035 | 校时 | 差异 | 差异 | R1 | 校时调用需要权限，失败明确暴露；本轮保持系统时间未修改。 |

## P · 外围、Setup 与共享能力（67 项）

本地定位范围：src/Starward/Features/Screenshot/；src/Starward/Features/Setting/；src/Starward/Features/ViewHost/；src/Starward/Features/Update/；src/Starward.Setup/；src/Starward.RPC/。行内进一步给出符号/调用或已确认缺口；具体根因的 file:line 在唯一报告。

| ID | 上游能力 | 上游定位/关键原文 | 分类 | 根因 | 已纠正的本地结论 |
| --- | --- | --- | --- | --- | --- |
| P001 | `ScreenCaptureService.Capture()` 入口 | `src/HoYoShadeHub/Features/Screenshot/ScreenCaptureService.cs:52`，**零调用点** | 增量 | — | 本地有效 Capture 入口位于 MainWindow 与 GamepadController；上游无调用。 |
| P002 | 截图热键 | `Features/Setting/HotkeyManager.cs:12` 仅 `ShowMainWindow`(id 44444, ALT+H)；`HotkeySetting.xaml.cs:33/44/55/69/91` 单热键 | 增量 | — | 本地另有截图热键 Alt+D。 |
| P003 | 采集实现（HDR/裁剪/编码/XMP） | `ScreenCaptureService.cs` 全段 | 对应 | — | HDR/裁剪/编码/XMP 已具备，本地另有 SDR 处理。 |
| P004 | 保存格式/质量配置 | `AppConfig.cs:790` ScreenCaptureSavedFormat、`:800` ScreenCaptureEncodeQuality | 对应 | — | 格式与质量配置已具备。 |
| P005 | 自动复制剪贴板/自动转 SDR | `AppConfig.cs:780`、`:773` | 对应 | — | 剪贴板及自动 SDR 配置已具备。 |
| P006 | 截图目录解析 | `ScreenshotPage.xaml.cs` 内 hk4e→`ScreenShot`、hkrpg→`StarRail_Data\ScreenShots`、bh3/nap→`ScreenShot` 硬编码；`backupFolder` 硬置 null（行号来自前段记录，未复验） | 对应 | — | 现有截图目录解析保留并扩展 Shade 路径。 |
| P007 | Shade 截图目录发现 | `AddShaderScreenshotFolders()` 硬编码 `UserDataFolder/HoYoShade/ScreenShot` 与 `.../OpenHoYoShade/ScreenShot` | 对应 | — | Shade 历史会话及新增目录消息已接入。 |
| P008 | 批量格式转换（全部命令与转换器） | `ImageBatchConvertWindow.xaml.cs`：`Button_Import_Click:171`、`Button_OutputFolder_Click:196`、`Button_StartConvert_Click:214`、`Button_Stop_Click:245`、`Button_Clear_Click:274`、`ListView_DragOver/Drop:292/:302`、`HyperlinkButton_SourceFileName_Click:342`、`OutputFileName_Click:359`、`DisableControls:377`、`RestoreControls:390`、`ConvertInternalAsync:421`、`ConvertImageAsync:478`、`ConvertJpegPngToAvifJxlAsync:557`、`ConvertAvifJxlToJpegPngAsync:608`、`ConvertJpegPngJxrWebpHeicToJpgPngAsync:659`、`ConvertJxrWebpHeicAvifJxlToAvifJxlAsync:687`、`SaveAsAvifAsync:717` | 对应 | — | 批量格式转换和相关编码器已有。 |
| P009 | 转换窗口资源释放 | `ImageBatchConvertWindow_Closed:75` + `CleanupResources():86` | 对应 | — | 转换窗口资源释放已具备。 |
| P010 | 文件夹管理-添加/打开/移除/保存/取消 | `ScreenshotFolderManageDialog.xaml.cs:87/:192/:209/:225/:244` | 对应 | — | 截图目录添加/打开/移除/保存/取消已具备。 |
| P011 | **一键全量备份截图** | `:112 BackupAllScreenshotsAsync`（`BackupAllScreenshotsCommand`），目标 `UserDataFolder/Screenshots`，`:150` 按 `IsSupportedExtension` 过滤，只补缺失文件 | 差异 | F24 | ScreenshotFolderManageDialog 上游 BackupAllFolders 存在；本地仅当前单目录备份。 |
| P012 | 页面命令/右键菜单（Open/CopyFile/CopyAsJPG/OpenInExplorer/OpenWithDefault/OpenWith/Delete/Info） | `ScreenshotPage.xaml.cs:396/:401/:594` 等 | 对应 | — | 截图页面打开/复制/浏览器/应用/删除/信息命令已具备。 |
| P013 | FileSystemWatcher 目录监听 | `ScreenshotPage.xaml.cs:254-258`（NotifyFilters.FileName + WatcherFilters） | 对应 | — | FileSystemWatcher 及离页释放已具备。 |
| P014 | 图片查看另存（AVIF/JXL/PNG 对话框与编码） | `ImageViewWindow2.xaml.cs:1374-1405` | 对应 | — | 实际路径 ImageViewWindow2 的 AVIF/JXL/PNG 另存均具备。 |
| P015 | 本地独有页面 | 无 | 增量 | — | ScreenshotFolderResolver 等为本地结构；ScreenshotPage2/旧 ImageViewWindow 无实际导航，不计功能。 |
| P016 | 覆盖层窗口 | `Features/Overlay/OverlayWindow.xaml`（空 Grid + `ScalarTransition`、`Opacity=0`）、`.xaml.cs`（TransparentBackdrop、IsAlwaysOnTop、Escape 隐藏、`ShowActive` 裁客户区） | 对应 | — | 覆盖层壳同构，上游也没有 FPS 性能面板。 |
| P017 | 前台窗口钩子 | `RunningGameService.cs:47 SetWinEventHook(EVENT_SYSTEM_FOREGROUND)`、`:60 GetLatestActiveGame`、`:109 OpenOverlayWindow`、`:126 WinEventProc` | 对应 | — | 前台窗口钩子同构。 |
| P018 | 游玩时长记录 | `PlayTimeService.cs`（`AppInstance.FindOrRegisterForKey($"playtime_{pid}")`、30000ms 记 Play、`MAX_INTERVAL = 60_000`） | 增量 | — | 游玩时长记录已有并扩展本地区服/Hypergryph。 |
| P019 | 时长记录子进程拉起 | `StartProcessToLogAsync` → `AppConfig.HoYoShadeHubExecutePath` + `playtime --biz --pid` | 对应 | — | 时长子进程启动参数同构，执行文件使用 Starward。 |
| P020 | 旧 biz 名兼容（pp_cbt1/hna_cbt1） | `PlayTimeService.cs:233/:246/:249/:272` SQL `(GameBiz=@biz OR (@biz='hyg_cbt1' AND GameBiz='pp_cbt1') OR ...)`；`PlayTimeButton.xaml.cs:63-83` 回落读键 | 适配 | — | 本地未采用 pp_cbt1/hna_cbt1 持久身份，沿用根配置 GameBiz；历史别名迁移为上游数据专属。 |
| P021 | 分辨率/语音/StarRailFPS/HDR 读写 | `GameSettingService.cs:39/:82/:118/:151/:186/:212/:249/:262/:289` | 增量 | — | 分辨率/语音/FPS/HDR 读写完整，另有 Hypergryph 能力。 |
| P022 | 注册表键选择 | `biz.GetGameRegistryKey()`；bh3 `GENERAL_DATA_V2_ScreenSettingData_h1916288658`、hkrpg `GraphicsSettings_PCResolution_h431323223`、hk4e `Screenmanager_Is_Fullscreen_mode_h3981298716`/`Width_h182942802`/`Height_h2627697771`、nap `Screenmanager_Fullscreen_mode_h3630240806`(≠3)、HDR `WINDOWS_HDR_ON_h3132281285`、语音 `GENERAL_DATA_h2389025596`/`LanguageSettings_LocalAudioLanguage_h882585060` | 对应 | — | 游戏注册表键选择等价，beta 具有独立 biz。 |
| P023 | 已安装判定（beta） | `GameSettingPage.xaml.cs`：`isInstalled = localVersion != null \&#124;\&#124; (CurrentGameBiz.IsBetaServer() && await _gameLauncherService.IsGameExeExistsAsync(CurrentGameId))` | 差异 | F1、F2 | 本地未走上游 beta+exe 存在分支；自定义启动可用，自动识别仍有差异。 |
| P024 | 设置页游戏覆盖 | hk4e/hkrpg/bh3/nap Emoji；bh3_global `CurrentGameId.Id` 映射（g0mMIvshDb→bh3_jp 等）；IsLanguageSettingEnable 限 hk4e/hkrpg | 增量 | — | 游戏设置页覆盖更多游戏和 Hypergryph FPS。 |
| P025 | GameSelector 命令 | `Pin():653`、`ShowFullBackground():711`、`AutoSearchInstalledGames():1188` | 对应 | — | GameSelector 核心命令已有，另增已安装游戏初始化。 |
| P026 | 服务器/beta 清单来源 | 硬编码：`GameFeatureConfig.cs:61-68`、`:276-330`；`GameSelector.xaml.cs:1221 IsBetaServer()`、`:1245-1248`；`AppConfig.cs:1002-1005`/`:1203-1206` install_path 兼容；`AppConfig.cs:1405-1448 MigrateBizSettings`；`DatabaseService.cs:932-937` 旧名迁移 | 适配 | F2 | 服务器/beta 清单由根参数维护；可执行名差异单列。 |
| P027 | beta 服务器显隐开关 | 无（beta 常显） | 增量 | — | 本地 ShowBetaServers 显隐开关已具备。 |
| P028 | beta 专用图标 | `GameBizIcon.cs:117`（`4bb2f9e21b6c64201692c4ea76a2faca_7020708978085976578.png`）；`:103-104` pp/hyg→icon_pp.jpg、hna/abc→icon_hna.jpg | 适配 | — | 图标按游戏家族统一，beta 专用图标为外观差异。 |
| P029 | nap beta exe 映射 | `GameLauncherService.cs:279-284`（ZZZ.exe/ZenlessZoneZeroBeta.exe/PetitPlanet.exe/NexusAnima.exe） | 差异 | F2 | 两个 nap 测试服当前同名 ZenlessZoneZero.exe；与上游不同。 |
| P030 | 托盘窗口 | `SystemTrayWindow.xaml.cs` 逐段（Acrylic、IsShownInSwitchers=false、OverlappedPresenter、DWMWCP_ROUND、CalculatePopupWindowPosition） | 适配 | — | 托盘主要行为已有，品牌图标/退出取消细节沿用 Starward。 |
| P031 | MainView 导航项 | Launcher/GameSetting/Screenshot + Setting（4） | 增量 | — | 主导航保留 Starward 更多原有页面，并加入 Shade。 |
| P032 | 启动更新检查 | `CheckUpdateOrShowRecentUpdateContentAsync`：`PendingFrameworkUpdateVersion/Name` 分支（changelog-only `UpdateWindow`）、`AppConfig.AutoCheckLauncherUpdateOnStartup`、`LauncherUpdateDownloadServer`、`UpdateService.CheckUpdateAsync(false, serverIndex)`、`AppConfig.LatestLauncherVersion` + `LauncherUpdateDetectedMessage` | 差异 | F7、F20 | Shade toast 与启动器更新存在；独立开关/源/完整框架内容提示有缺口。 |
| P033 | 系统代理提示 | `CheckSystemProxy` 探测 `https://hoyosha.de/`，1500ms 延迟 | 对应 | — | 主界面系统代理提示存在，检测域名按品牌区分。 |
| P034 | OOBE 问候动画 | `WelcomeOOBEView.xaml.cs`：`_cts`、`event Action? Completed`、Greeting1/2/3、Composition 600/550/2000/500/450ms、CubicBezier(0.1,0.9)(0.2,1.0)、PointerPressed/KeyDown 跳过、黑底 32px 文本 + SkipHint；标记 `AppConfig.cs:344 WelcomeOOBECompleted` | 差异 | F21 | 缺首次 OOBE 问候及完成状态。 |
| P035 | Welcome 首次运行向导-数据目录 | `WelcomeView.xaml.cs InitializeDefaultUserDataFolder`（removable+portable→parentFolder、removable→`<drive>:\.HoYoShadeHubData`、portable→parentFolder、else `%APPDATA%\HoYoShadeHub`）、`CheckWritePermissionAsync`、`CheckWebView2Support`、`CheckWebpDecoderSupportAsync` | 对应 | — | 首次数据目录选择、写权限及依赖提示同构。 |
| P036 | Welcome-语言选择器 | `InitializeLanguageSelector`（跟随系统 + Localization.LanguageList，改动即写 `AppConfig.Language` + SaveConfiguration + `LanguageChangedMessage`） | 差异 | F21 | 首次欢迎阶段缺语言选择，设置页语言选择已有。 |
| P037 | Welcome-系统代理状态 | `RefreshSystemProxyStatus` 探测 `https://hoyosha.de/` → `SettingPage_SystemProxyEnabled/Disabled` | 差异 | F21 | 首次欢迎页缺系统代理状态，主界面提示已有。 |
| P038 | Welcome-测速/延迟 | `TestSpeedAsync`：`https://speed.cloudflare.com/__down?bytes=102400`，10s 超时，NetworkDelay/Speed，失败提示 `WelcomeView_NetworkErrorYouCanContinueUsingHoYoShadeHubButYouWonTReceiveFutureUpdates` | 差异 | F21 | 首次欢迎页缺测速/延迟入口。 |
| P039 | Welcome-DoH/ECH 预配置 + 跳转 QuickSetup | `Hyperlink_NetworkSettings_Click` → `NetworkSettingDialog{IsWelcomeMode,...}` 缓存 `_welcomeEnableDoh/_welcomeDohProvider/_welcomeEnableEch`；`Start()` 落盘三项 + `NavigateToQuickSetupPageMessage()` | 差异 | F21 | 首次网络预配置/跳转一键安装流程缺失；ShadePage 网络及一键安装已有。 |
| P040 | Update 窗口-下载服务器选择 | `UpdateWindow.xaml:116-128 Grid_DownloadServer` + ComboBox | 差异 | F20 | UpdateWindow 缺启动器下载源选择。 |
| P041 | Update 窗口-框架更新复选框 | `:169 CheckBox_FrameworkUpdate`（ShowUpdateContentAfterFrameworkUpdate） | 差异 | F7 | UpdateWindow 缺框架更新内容复选框；当前通过 Shade 通知入口处理。 |
| P042 | 自更新执行位置 | RPC 流式：`Features/Update/UpdateService.cs:240 Updater.UpdaterClient`、`HoYoShadeHub.RPC/Update/UpdateController.cs:34/:46/:48`、`Update.proto:10-12`、`RPC/Program.cs:129` | 适配 | — | 自更新在主进程下载，差量更新真实存在；上游改用 RPC。 |
| P043 | 更新安装提权调用 | `SetupService.cs:235-241` runas + `update --InstallFolder --OldVersion --NewVersion --Preview --pid` | 对应 | — | Setup 更新安装的 runas 与参数同构。 |
| P044 | 更新检查节流 | `CheckUpdateAsync(false, serverIndex)`，无节流，`AutoCheckLauncherUpdateOnStartup` 控制 | 适配 | — | 现有 1h/6h 节流沿用 Starward，自动检查控制差异归 F20。 |
| P045 | Setup 工程结构 | Views 5 + Services 6 | 对应 | — | Setup 工程核心窗口/服务结构存在。 |
| P046 | 隐私政策复选框 | `Setup/Views/InstallWindow.cs:174-177` | 对应 | — | 安装隐私政策确认已具备。 |
| P047 | 快捷方式 | `:459-470`（开始菜单 `Programs/HoYoShade Hub` + 桌面 `HoYoShade Hub.lnk`）、`:477` exe | 适配 | — | 快捷方式/安装标记使用 Starward 品牌。 |
| P048 | **`/S` 静默安装/卸载** | `Setup/Views/WindowBase.cs:13 SilentMode = args.Any(x => x == "/S")`；`InstallWindow.cs:241-244`、`:325-330`（目录名须 "HoYoShade Hub"，否则 stderr + `Exit(1)`）、`:376-379`（`Exit(0)`）、`:384-387`；`UninstallWindow.cs:186-189/242-245/255-258/335-338` | 差异 | F23 | 缺 /S 静默安装/卸载、相应退出码与 QuietUninstallString；同名进程终止缺安装目录过滤。 |
| P049 | 安装器下载服务器/代理回退 | `SetupService.DownloadSetupAsync(detail, serverIndex)`、`CloudProxyManager.GetAutoSelectFallbackSequence(true)`、`LauncherUpdateProxyManager.GetAllProxiesForServer`、三次重试 + Range 续传、`CheckSHA256Async` | 适配 | F20 | 安装器更新源可选能力缺失；自动回退/额外校验沿用本地既有边界，禁止新增 sha。 |
| P050 | UrlProtocol 注册表 | `UrlProtocolService.RegisterProtocol` → `HKCU\Software\Classes\HoYoShadeHub`、`"URL:HoYoShadeHub Protocol"`、`"HoYoShadeHub.exe,1"`、`HoYoShadeHubExecutePath`/`HoYoShadeHubLauncherExecutePath` | 对应 | — | 协议注册键与 exe 采用 Starward 名称。 |
| P051 | UrlProtocol 处理分支 | `HandleUrlProtocolAsync`：`startgame`（GameBiz.TryParse + GameId.FromGameBiz + install_path → StartGameAsync）、`playtime`（pid/整体）、`test`→false；异常 MessageBox "HoYoShadeHub" | 增量 | — | 协议处理有 catch 与本地区服/Hypergryph 超集，撤回协议全面崩溃误判。 |
| P052 | UrlProtocol 入口 | `Program.cs:114`、`App.xaml.cs:80 TestUrlProtocolWindow` | 对应 | — | Program/App 协议激活入口具备。 |
| P053 | RPC 服务拉起/环境 | `RpcService.cs`：`ERROR_CANCELLED=0x000004C7`、runas `rpc {StartupMagic} {pid}`、DeadlineExceeded 提示杀软、`EnviromentMessage{ParentProcessId, KeepRunningOnExited, DownloadRateLimit}` | 对应 | — | RPC 拉起与环境消息具备，超时清晰暴露。 |
| P054 | RPC 工程能力面 | `HoYoShadeHub.RPC` 含 `HoYoShadeInstall/`、`Update/`（Shade/更新域） | 适配 | — | RPC 的 GameInstall 保留；Shade/更新当前用户服务保持既有边界。 |
| P055 | 提权点清单 | `Program.cs:50`（整程序 runas 重启）、`RpcService.cs:61`、`RPC/RpcClientFactory.cs:36`、`SetupService.cs:238`、`HoYoShadeDownloadView.xaml.cs:1594`、`QuickSetupView.xaml.cs:765`、`GameLauncherService.cs:395`/`:409` | 差异 | R1 | UI 整体提权与上游不同；普通/回退启动分支权限分别记录，保持未运行。 |
| P056 | `WelcomeOOBECompleted` | `AppConfig.cs:344` | 差异 | F21 | WelcomeOOBECompleted 完成偏好缺失。 |
| P057 | `AutoCheckLauncherUpdateOnStartup` | `AppConfig.cs:354` | 差异 | F20 | 启动器 AutoCheckLauncherUpdateOnStartup 开关缺失。 |
| P058 | `LauncherUpdateDownloadServer` | `AppConfig.cs:885` | 差异 | F20 | 启动器下载源偏好缺失，模块下载源已有。 |
| P059 | `DefaultDisableVideoBackgroundPlayback` | `AppConfig.cs:484`（默认 true）；`BackgroundService.cs:165` 置 `bg.StopVideo = true`；`GeneralSetting.xaml:60-67` + `.xaml.cs:86-93` | 差异 | F22 | 缺默认停止视频背景开关及应用接线。 |
| P060 | 其余 Shade/网络配置（`HoYoShadeFrameworkDownloadServer:894`、`EnableHoYoShadePreviewChannel:849`、三个 AutoCheck `:858/:867/:876`） | 有 | 差异 | F7 | Shade 网络偏好已有；框架预览/双独立更新开关缺失。 |
| P061 | 两侧共有配置抽样 27 项 | `AppConfig.cs:334…810` | 对应 | — | 抽样 27 项共有偏好均存在；该行仅代表这 27 项。 |
| P062 | 本地独有配置 | 无 | 增量 | — | 账号切换、Gamepad、Hypergryph 与其他本地配置保留。 |
| P063 | Setting 页结构 | `GeneralSetting.xaml:20-67`（含 MainInterface 视频背景开关）+ `:71+` 网络区；`FileManageSetting.xaml:130-888` Shade 框架管理区 | 适配 | F19、F22 | Shade 管理集中在 ShadePage；视频背景和网络状态差异分别列根因。 |
| P064 | AdvancedSetting / AboutSetting | URLProtocol + RPC 区；About 无许可证/第三方声明 UI | 对应 | F20 | Advanced/基础 About 能力存在；更新专属能力差异单列。 |
| P065 | 许可 | 根 `LICENSE`（MIT, © 2025 哆啦D夢\&#124;DuolaD）+ `Starward_LICENSE`（MIT, © 2023 Scighost，与本地 `LICENSE` 头部逐字相同） | 适配 | — | 保留 Starward MIT 并附 HoYoShade-Hub MIT 归属；上游品牌不替换本地品牌。 |
| P066 | app.manifest | `name="HoYoShadeLauncher.app"`，其余逐字相同，**均无** `requestedExecutionLevel` | 适配 | R1 | manifest 除名称相近且都无 requestedExecutionLevel；上游提权来自 Program。 |
| P067 | 资源 | `src/HoYoShadeHub/Resources/` 仅 `curl.exe`；无 `Assets/`，图标为 `src/HoYoShadeHub/logo.ico` | 适配 | — | 本地资源/许可路径与外置 curl 方式沿用既定结构。 |

## C · 主会话交叉核准（1 项）

| ID | 上游能力 | 上游定位/关键原文 | 分类 | 根因 | 已纠正的本地结论 |
| --- | --- | --- | --- | --- | --- |
| C001 | 多客户端安装目录 | `src/HoYoShadeHub/Features/GameLauncher/GameLauncherSettingDialog.xaml.cs:1192-1308`、`src/HoYoShadeHub/Features/GameLauncher/GameInstallPathItemDialog.cs` 与 AppConfig 选中索引 | 差异 | F13 | 本地 `src/Starward/Features/GameLauncher/GameLauncherSettingDialog.xaml.cs:247,347,495` 仅单一 InstallPath；同 GameBiz 多副本选择缺少入口。F5 另管所选目录向外部传递。 |

## 主会话纠错记录

恢复确有 ValidateRestoredProfile；版本比较确有 NuGetVersion；旧根改名保留完整快照；RemovePackage 可回到无已装包；顶层 fx/fxh/addonfx 可导入；addon32 拒绝符合 x64；一般数据库备份及缓存管理已存在；协议捕获异常；截图查看实际使用 ImageViewWindow2；PageBase 常规导航创建新实例；两个框架更新偏好以 CallerMemberName 取独立键；ROOT_PATH 为模板 token；runtime 注入后存在 perform_cleanup。全部已从原始探子结论中修正。

后续实现负责人为主会话，按报告顺序推进。既定严格 ECH、手选源、模块网络作用域、品牌与 GameBiz 身份继续生效；运行/系统动作按独立授权。
