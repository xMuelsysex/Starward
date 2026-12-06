# Starward 项目文件职责解读

> 本报告面向“快速理解项目结构和每类文件职责”。仓库中排除 `bin/`、`obj/` 后，`src/` 下约有 645 个源码文件，其中大量文件是 API 响应 DTO、XAML 视图和本地化资源。为了保持可读性，入口、服务、配置、协议、构建脚本逐文件解释；纯模型/资源/本地化文件按命名规则和目录族群解释。

## 1. 总体架构

Starward 是一个 Windows WinUI 3/.NET 启动器。主应用负责 UI、配置、数据库和业务编排；共享核心库负责外部 API 客户端与数据模型；RPC 侧车进程负责需要管理员权限或长任务的安装、卸载、更新；C++ Launcher 负责便携包外层启动和旧版本清理；Setup 工具链负责打包、差分和发布元数据。

```mermaid
flowchart LR
    User["用户 / starward:// / 命令行"] --> Main["src/Starward WinUI 主程序"]
    Main --> Core["src/Starward.Core API 客户端 + DTO"]
    Main --> Db["SQLite / Dapper 用户数据"]
    Main --> Lang["src/Starward.Language UI 文案"]
    Main --> RpcClient["Features/RPC RpcService"]
    RpcClient --> Pipe["Named Pipe gRPC"]
    Pipe --> RPC["src/Starward.RPC 管理员侧车"]
    RPC --> SetupCore["src/Starward.Setup.Core 更新模型/客户端"]
    RPC --> Net["HoYoPlay / Hypergryph / GitHub / Starward CDN"]
    Launcher["src/Starward.Launcher 外层启动器"] --> Main
    Scripts["build.ps1 / publish.ps1 / metadata.ps1"] --> Launcher
    Scripts --> SetupBuild["src/Starward.Setup.Build"]
```

核心依赖方向是：

`Starward` → `Starward.Core` / `Starward.Language` / `Starward.RPC` / `Starward.Setup.Core`

`Starward.RPC` → `Starward.Core` / `Starward.Setup.Core`

`Starward.Setup.Build` → `Starward.Setup.Core`

`Starward.Core` 和 `Starward.Language` 不依赖 UI，职责较纯。

## 2. 根目录文件

| 文件/目录 | 作用 |
| --- | --- |
| `AGENTS.md` | 项目内 AI 协作说明，包含 Trellis 工作流和本仓库输出/行为规范。 |
| `README.md` | 英文项目介绍、安装要求、开发依赖、截图和致谢。说明 Starward 是第三方 HoYoPlay 替代启动器。 |
| `LICENSE` | 项目许可证。 |
| `Starward.slnx` | Visual Studio 解决方案文件，列出 7 个项目：主 WinUI、Core、Language、RPC、Setup.Core、Setup.Build、C++ Launcher。 |
| `global.json` | 固定 .NET SDK 版本为 `10.0.103`，保证本地和 CI 构建一致。 |
| `.editorconfig` | 编辑器/代码风格配置，作为解决方案项被引用。 |
| `.gitignore` | Git 忽略规则。 |
| `build.ps1` | 构建便携目录：`dotnet publish src/Starward`，再用 MSBuild 构建 C++ Launcher，最后写 `version.ini` 指向当前 `app-{version}/Starward.exe`。 |
| `publish.ps1` | 发布流水脚本：调用 `build.ps1`，生成 7z 便携包，调用 `Starward.Setup.Build` 生成整包 manifest、差分包和 release info。会按 GitHub release tag 生成最近版本差分。 |
| `metadata.ps1` | 生成更新元数据：压缩便携包，计算文件 hash/size，生成 `version_preview_*.json` 和 `release_preview_*.json`，并把单文件移动到按 hash 命名的 separate files 目录。 |
| `crowdin.yml` | Crowdin 本地化同步配置。 |
| `package.json` / `package-lock.json` | 当前只声明 `@openai/codex` 依赖，属于开发/AI 工具依赖，不参与应用运行。 |
| `node_modules/` | npm 依赖安装输出，生成目录，不属于应用源码。 |
| `.github/ISSUE_TEMPLATE/*.yml` | GitHub issue 模板：bug、feature、question。 |
| `.github/workflows/build.yml` | CI 构建：Windows runner，安装 .NET 和 MSBuild，对 Debug/Release + x64/arm64 组合构建 C++ Launcher 和 WinUI app，并上传 artifact。 |
| `.github/workflows/publish_preview*.yml` | 预览版发布自动化。 |
| `.github/workflows/convert_preview_to_stable.yml` | 将 preview 发布转为 stable 的自动化。 |
| `.trellis/` | Trellis 任务、规范、工作流、开发者工作区。`.pi/project/spec/` 是编码规范，`.pi/project/tasks/` 是任务记录。 |
| `.codex/` / `.claude/` | Codex/Claude 的项目级 agent、hook、配置。辅助 AI 工作流，不是产品代码。 |
| `.serena/` / `.ace-tool/` | 代码索引或辅助工具配置。 |
| `.vscode/launch.json` / `.vscode/tasks.json` | VS Code 调试与任务配置。 |

## 3. `docs/` 文档

| 文件族 | 作用 |
| --- | --- |
| `docs/README.*.md` | README 的多语言版本，例如 `zh-CN`、`ja-JP`、`vi-VN`、`th-TH`、`ru-RU`。 |
| `docs/Localization.md` / `Localization.*.md` | 本地化贡献指南及翻译说明。 |
| `docs/Privacy.md` / `Privacy.*.md` | 隐私政策的多语言版本。 |
| `docs/ThirdParty.md` | 第三方库/组件清单与致谢。 |
| `docs/UrlProtocol.md` | `starward://` URL 协议说明，对应 `Features/UrlProtocol`。 |

## 4. `src/Starward` 主 WinUI 应用

这是产品主程序，约 310 个非生成源码文件。它负责 UI、用户配置、SQLite 数据库、页面导航、游戏启动、抽卡记录、战绩展示、截图、设置、更新入口，以及调用 RPC 侧车完成高权限/长耗时任务。

### 4.1 主项目入口与配置

| 文件 | 作用 |
| --- | --- |
| `src/Starward/Starward.csproj` | 主 WinUI 项目。目标框架 `net10.0-windows10.0.26100.0`，最低 Windows 10 1809；引用 WinUI、CommunityToolkit、Dapper、SQLite、Serilog、Starward.Assets/Codec/NativeLib 等；引用 Core/Language/RPC/Setup.Core。 |
| `src/Starward/Program.cs` | 自定义入口点。处理命令行：`rpc` 启动 RPC runner，`playtime` 记录游戏时长，`startgame` 直接启动游戏，`starward://` 走 URL 协议；否则启动 WinUI `App`。还负责进程级未处理异常日志。 |
| `src/Starward/App.xaml` | 应用级 XAML 资源入口，注册全局资源字典/样式。 |
| `src/Starward/App.xaml.cs` | WinUI 应用生命周期：暗色主题、单实例重定向、托盘隐藏启动、主窗口创建、GC 定时器、UI 未处理异常日志、退出时恢复手柄 Guide 键。 |
| `src/Starward/AppConfig.Common.cs` | `AppConfig` 通用静态状态：JSON 选项、进程路径、设备 ID、会话 ID、表情资源 URI。 |
| `src/Starward/AppConfig.Configuration.cs` | 配置来源和运行环境：版本号、便携模式、可移动磁盘判断、缓存目录、config.ini/注册表读写、语言、用户数据目录、WebView2 数据目录、管理员检测。 |
| `src/Starward/AppConfig.Setting.cs` | 应用设置访问层。把大量设置封装成静态属性，底层经 `DatabaseService` 的 KVT 表持久化，例如当前游戏、更新策略、下载限速、快捷键、系统托盘、截图文件夹、游戏账号切换等。 |
| `src/Starward/AppConfig.ServiceProvider.cs` | DI 和日志中心。创建 Serilog 文件日志、注册 HttpClient 默认策略、注册 Core client、业务 Service、Update/RPC/GameInstall 等单例/瞬态服务。 |
| `src/Starward/app.manifest` | Windows 应用清单，声明运行权限、兼容性和应用行为。 |
| `src/Starward/logo.ico` | 主应用图标。 |
| `src/Starward/Properties/launchSettings.json` | 本地调试启动配置。 |

### 4.2 通用 UI 框架、控件、转换器、帮助类

| 目录/文件 | 作用 |
| --- | --- |
| `Frameworks/PageBase.cs` | 页面基类，供功能页复用导航、生命周期或通用 UI 行为。 |
| `Frameworks/WindowEx.cs` | 窗口基类，封装 WinUI Window 扩展行为。 |
| `Controls/CachedImage.cs` | 带缓存的图片控件，减少重复下载/解码。 |
| `Controls/ColorRectChart.xaml(.cs)` | 颜色矩形图控件，用于统计/图表类展示。 |
| `Controls/ColorfulTextBlock.xaml(.cs)` | 彩色文本显示控件。 |
| `Converters/*Converter.cs` | XAML 绑定转换器：布尔/可见性互转、对象/集合为空判断、字节长度文本、时间跨度文本、颜色到 Brush。 |
| `Helpers/AccentColorHelper.cs` | 系统/应用强调色处理。 |
| `Helpers/ClipboardHelper.cs` | 剪贴板读写封装。 |
| `Helpers/DriveHelper.cs` | 磁盘/可移动设备判断，主应用侧版本。 |
| `Helpers/FileCache.cs` | 文件缓存初始化和路径管理。 |
| `Helpers/FileDialogHelper.cs` / `FileDialogNative.cs` | 文件/文件夹选择对话框封装，含原生 COM 调用。 |
| `Helpers/FileHashHelper.cs` | 文件 hash 计算。 |
| `Helpers/InAppToast.cs` | 应用内 toast 行为。 |
| `Helpers/PointerCursor.cs` | XAML 附加属性/行为，用于设置鼠标指针。 |
| `Helpers/SystemBackdropHelper.cs` / `TransparentBackdrop.cs` | Mica/Acrylic/透明背景等系统背板效果。 |
| `Helpers/SystemUIHelper.cs` | 系统 UI、窗口外观、主题相关辅助。 |
| `Helpers/XamlRootExtension.cs` | 从控件获取 `XamlRoot` 等 WinUI 扩展。 |
| `Helpers/Enumeration/EnumItemsSource.cs` | 把枚举转成可绑定列表。 |
| `Helpers/Enumeration/LocalizationKeyAttribute.cs` | 给枚举值标记本地化 key。 |

### 4.3 `Features/` 功能模块

Starward 的业务基本按功能纵切。命名规律很稳定：

* `*.xaml` 是界面结构。
* `*.xaml.cs` 是页面/控件代码后置，通常负责绑定、事件、异步加载。
* `*Service.cs` 是业务逻辑、网络/数据库/系统调用编排。
* `*Message.cs` 是 CommunityToolkit messenger 事件消息。
* `*Converter.cs` 是该模块专用 XAML 转换器。
* 普通名词类多为页面状态、数据库记录或 API 展示模型。

| 模块 | 文件职责 |
| --- | --- |
| `Features/ViewHost` | 应用外壳。`MainWindow.xaml(.cs)` 是主窗口；`MainView.xaml(.cs)` 是主要导航视图；`WelcomeView`/`BlankPage` 是初始/空白界面；`SystemTrayWindow` 管理托盘；`MainWindowCloseDialog` 和 `MainWindowCloseOption` 管理关闭行为；各 `*Message` 通知窗口状态、导航、欢迎页完成、可移动设备变化等。 |
| `Features/GameSelector` | 游戏/区服选择 UI。`GameSelector.xaml(.cs)` 是选择器控件；`GameBizDisplay`/`GameBizIcon` 描述显示文本和图标；`NoAnimationImageExStyle.xaml` 是图标显示样式；`MainWindowDragRectAdaptToGameIconMessage` 通知主窗口拖拽区域适配。 |
| `Features/GameLauncher` | 启动器核心页面。`GameLauncherPage.xaml(.cs)` 是主启动页；`GameLauncherService` 读写安装路径、启动游戏、处理游戏状态；`GameAuthLoginService`/`GameAuthLoginButton` 处理登录授权；`StartGameButton`、`StartGameAction`、`GameState` 管理启动按钮和状态；`GameBannerAndPost`、`GameNoticeService`、`GameNoticeWindow`、`GamePostGroup` 展示公告/轮播/帖子；`GameConfigIni` 处理游戏 ini 配置；`*Message` 通知安装路径、公告设置、游戏开始、公告窗口关闭。 |
| `Features/GameInstall` | 主应用侧安装 UI 和 RPC 编排。`InstallGameDialog`/`PreDownloadDialog` 是安装/预下载对话框；`PreDownloadButton` 是入口控件；`GameInstallService` 调用 RPC 安装服务并同步进度；`GamePackageService` 获取/适配游戏包信息；`GameInstallTaskStartedMessage` 通知任务开始。 |
| `Features/RPC` | `RpcService` 负责检查/拉起管理员 RPC 侧车，创建 gRPC client，设置父进程、后台保活和下载限速。 |
| `Features/HoYoPlay` | `HoYoPlayService` 是主应用侧 HoYoPlay 元数据聚合服务。 |
| `Features/Database` | `DatabaseService` 管理 SQLite 连接、迁移、KVT 设置、数据库备份；`DapperSqlMapper` 注册 Dapper 类型转换器。 |
| `Features/Background` | 背景图/视频/强调色。`AppBackground` 是背景控件；`BackgroundService` 管理背景资源；`BackgroundViewPage/Window` 浏览背景；`BackgroundFileItem` 描述文件；`*ChangedMessage` 同步背景、强调色、视频音量；`AppBackgroundImageExStyle.xaml` 是背景图片样式。 |
| `Features/CloudGame` | 云游戏入口。`CloudGameButton` 是 UI；`CloudGameService` 管理云游戏链接/状态。 |
| `Features/Codec` | 图片/视频编码和颜色处理。`ImageLoader`/`ImageSaver`/`ImageThumbnail`/`ImageInfo` 负责图片加载、保存、缩略图和元数据；`VP9Helper` 检测/辅助 VP9；`HDR10GammaEffect`、`SrgbGammaEffect`、`UhdrGainmapEffect` 是 Win2D/ComputeSharp 图像效果。 |
| `Features/Gacha` | 抽卡记录。`GachaLogPage` 是通用记录页；`GachaLogService` 是抽象基类；`GenshinGachaService`、`StarRailGachaService`、`ZZZGachaService`、`ArknightsGachaService` 是各游戏实现；`GenshinBeyondGacha*` 处理原神集录祈愿；`CloudGameGachaWindow` 处理云游戏记录；`ArknightsGachaCredentialWindow` 处理明日方舟凭据；`GachaStatsCard`/`ZZZGachaStatsCard` 统计卡片；`DeleteGachaLogDialog` 删除确认；`GachaLogItemEx`、`GachaTypeStats`、`GachaBanner` 等是展示/统计模型；`UIGF/` 是 UIGF 导入导出；`ZZZGachaToolbox/` 是绝区零抽卡工具箱数据/窗口；各 rarity converter 负责颜色/图标映射。 |
| `Features/GameRecord` | 战绩/实时便笺 UI。`GameRecordPage` 总入口；`GameRecordService` 调用 Core 战绩 client；`LoginPage`/`BBSWebBridge` 登录米游社/HoYoLAB；`BattleChronicleWindow` 展示战绩窗口；`DailyNote/` 是实时便笺按钮；`Genshin/` 是深渊、幻想真境剧诗、幽境危战、札记页；`StarRail/` 是忘却之庭、虚构叙事、末日幻影、差分宇宙/模拟宇宙、开拓月历等页；`ZZZ/` 是式舆防卫战、危局强袭战、绳网月报页；`*Converter` 负责图标、颜色、罗马数字等 UI 映射。 |
| `Features/GameAccount` | 游戏账号切换。`GameAccount` 是账号模型；`GameAccountService` 保存/切换账号数据；`GameAccountSwitcher` 是 UI；`GameAccountUidStringConverter` 格式化 UID。 |
| `Features/GameSetting` | 游戏设置页。`GameSettingPage` 是界面；`GameSettingService` 读写游戏图形/注册表/配置；`GenshinHDRLuminanceSettingDialog` 是原神 HDR 对话框；`GraphicsSettings_*` 是 Unity/游戏图形设置模型。 |
| `Features/GamepadControl` | 手柄控制。`GamepadController` 管理手柄输入/Guide 键；`SimulateInputTipsWindow` 显示模拟输入提示。 |
| `Features/Overlay` | 游戏运行叠加/运行检测。`RunningGameService` 检测运行中的游戏；`RunningGame` 是运行状态模型；`OverlayWindow` 是叠加窗口。 |
| `Features/PlayTime` | 游戏时长。`PlayTimeService` 记录/查询时长；`PlayTimeButton` 展示入口；`PlayTimeItem`/`PlayTimeState` 是记录和状态。 |
| `Features/Screenshot` | 截图管理。`ScreenshotPage`/`ScreenshotPage2` 是图库页；`ImageViewWindow`/`ImageViewWindow2` 是查看器；`ImageBatchConvertWindow` 批量转换；`ScreenCaptureService`、`ScreenCaptureHelper`、`ScreenCaptureContext`、`ScreenCaptureInfoWindow` 负责截屏；`ScreenshotFolderManageDialog` 管理文件夹；`ScreenshotItem`/`ScreenshotFolder`/`ScreenCaptureItem` 是模型；`ZoomFactorPercentConverter`、`ScrollViewerExtensions` 是 UI 辅助。 |
| `Features/SelfQuery` | 米游社自助查询。`SelfQueryPage` 是页面；`SelfQueryService` 调 Core client；`SelfQueryStatsNumberConverter` 格式化统计数字。 |
| `Features/Setting` | 设置中心。`SettingPage` 容器；`GeneralSetting`、`DownloadSetting`、`FileManageSetting`、`ScreenshotSetting`、`HotkeySetting`、`GamepadControlSetting`、`ToolboxSetting`、`AdvancedSetting`、`AboutSetting` 是各设置页；`HotkeyManager` 管理全局快捷键；`HotkeyInput` 是快捷键录入控件；`ToolboxItem` 是工具箱项；`LanguageChangedMessage` 通知语言变化。 |
| `Features/Update` | 更新。`UpdateService` 检查更新；`SetupService` 和 RPC/Setup.Core 协作执行更新；`UpdateWindow` 展示更新 UI；`LogUploadClient`/`LogUploadService`/`LogUploadRequestBase` 上传日志。 |
| `Features/UrlProtocol` | URL 协议。`UrlProtocolService` 解析 `starward://`；`TestUrlProtocolWindow` 调试协议。 |
| `Features/GameFeatureConfig.cs` | 按游戏/区服控制功能可用性，例如哪些游戏显示战绩、抽卡、设置、截图等入口。 |

### 4.4 `Assets/`

| 文件/目录 | 作用 |
| --- | --- |
| `Assets/Image/bg_arknights.png` | 明日方舟启动器背景图资源。当前工作区中已有未提交修改。 |
| `Assets/Image/thumbnail_arknights.jpg` | 明日方舟缩略图资源。当前工作区中已有未提交修改。 |
| `Assets/Image/icon_arknights.jpg` | 明日方舟图标资源。 |
| 其它图片资源 | 通过 `Starward.csproj` 的 `Content Include="Assets\**"` 复制到输出目录，运行时用 `ms-appx:///Assets/...` 或文件路径加载。 |

## 5. `src/Starward.Core` 共享核心库

Core 是无 UI 的共享层，约 260 个源码文件。它主要定义游戏标识、外部 API 客户端、API 响应模型、JSON 源生成上下文和转换器。

| 文件/目录 | 作用 |
| --- | --- |
| `Starward.Core.csproj` | `net10.0` 类库，启用 nullable/implicit usings；配置 `CoreLang.resx` 生成强类型资源。 |
| `GlobalUsing.cs` | Core 项目全局 using。 |
| `GameBiz.cs` | 核心游戏/区服标识 record struct，是项目内贯穿 UI、数据库、API、RPC 的业务键。 |
| `GameRegistry.cs` | 游戏注册表信息模型/读取辅助。 |
| `AudioLanguage.cs` | 语音包语言枚举。 |
| `LanguageUtil.cs` | 语言/区域转换辅助。 |
| `EnumExtension.cs` | 枚举扩展方法。 |
| `miHoYoApiException.cs` | 米哈游接口错误异常。 |
| `miHoYoApiWrapper.cs` | 米哈游接口通用 wrapper 模型。 |
| `JsonConverter/DateTime*.cs` | 处理接口中不同形式的时间字段：字符串、对象、时间戳。 |
| `JsonConverter/TimeSpanSecondJsonConverter.cs` | 秒数字/字符串到 `TimeSpan` 的转换。 |
| `JsonConverter/GameBizJsonConverter.cs` | `GameBiz` JSON 转换。 |
| `HoYoPlay/HoYoPlayClient.cs` | HoYoPlay 元数据 API 客户端。 |
| `HoYoPlay/GameId.cs` / `LauncherId.cs` | 游戏 ID、启动器 ID 抽象与映射。 |
| `HoYoPlay/GameInfo.cs` | 游戏基础信息、展示配置、区服配置。 |
| `HoYoPlay/GameContent.cs` | 启动器内容：banner、post、社媒链接。 |
| `HoYoPlay/GamePackage.cs` | 游戏包版本、资源、文件模型。 |
| `HoYoPlay/GameBranch.cs` | 分支/渠道包模型。 |
| `HoYoPlay/GameSophonChunkBuild.cs` / `GameSophonPatchBuild.cs` | Sophon 分块下载/补丁 manifest 模型。 |
| `HoYoPlay/GameConfig.cs` | 游戏配置和下载模式模型。 |
| `HoYoPlay/GameBackground.cs` / `GameImage.cs` | 背景和图片资源模型。 |
| `HoYoPlay/GameChannelSDK.cs` | 渠道 SDK 包模型。 |
| `HoYoPlay/GameDeprecatedFile.cs` | 废弃文件清理配置模型。 |
| `HoYoPlay/GameScanInfo.cs` | 扫描本地游戏安装信息模型。 |
| `HoYoPlay/WPFPackage.cs` | WPF/launcher 包信息模型。 |
| `HoYoPlay/HoYoPlayJsonContext.cs` | System.Text.Json 源生成上下文。 |
| `Hypergryph/HypergryphClient.cs` | 鹰角/明日方舟相关接口客户端。当前工作区新增目录。 |
| `Hypergryph/HypergryphGamePackage.cs` | 明日方舟包信息模型和转换逻辑。 |
| `Hypergryph/HypergryphJsonContext.cs` | Hypergryph JSON 源生成上下文。 |
| `Gacha/GachaLogClient.cs` | 抽卡记录客户端抽象基类。 |
| `Gacha/GachaLogItem.cs` / `GachaLogQuery.cs` / `GachaLogResult.cs` | 抽卡记录通用 item、查询参数、分页结果。 |
| `Gacha/IGachaType.cs` / `UndefinedGachaType.cs` | 抽卡类型接口与兜底类型。 |
| `Gacha/GachaItemIdJsonConverter.cs` | 抽卡 item id 特殊转换。 |
| `Gacha/GachaLogJsonContext.cs` | 抽卡 JSON 源生成上下文。 |
| `Gacha/Genshin/*` | 原神抽卡：`GenshinGachaClient` 调接口，`GenshinGachaType` 表示卡池类型，`GenshinGachaInfo/Item/Wiki` 是元数据和记录模型，`GenshinBeyondGacha*` 处理集录祈愿。 |
| `Gacha/StarRail/*` | 崩铁抽卡：client、type、info wrapper、item、wiki。 |
| `Gacha/ZZZ/*` | 绝区零抽卡：client、type、info、item、wiki。 |
| `Gacha/Arknights/*` | 明日方舟抽卡：`ArknightsGachaClient`、凭据、角色信息、卡池分类/类型、历史结果、item、API wrapper。 |
| `GameNotice/GameNoticeClient.cs` | 游戏公告 API 客户端。 |
| `GameNotice/AlertAnn.cs` | 公告响应模型。 |
| `GameNotice/GameNoticeJsonContext.cs` | 公告 JSON 上下文。 |
| `Metadata/MetadataClient.cs` | Starward 元数据/版本 API 客户端。 |
| `Metadata/VersionRelease.cs` | 版本发布模型。 |
| `Metadata/Github/*` | GitHub release/asset/author/uploader/markdown request 模型。 |
| `Metadata/MetadataJsonContext.cs` | 元数据 JSON 上下文。 |
| `SelfQuery/SelfQueryClient.cs` | 自助查询接口客户端。 |
| `SelfQuery/*QueryType.cs` | 原神/崩铁/绝区零查询类型枚举。 |
| `SelfQuery/*QueryItem.cs` | 各游戏查询记录 item 模型。 |
| `SelfQuery/SelfQueryUserInfo.cs` / `SelfQueryListWrapper.cs` | 用户信息和列表 wrapper。 |
| `SelfQuery/SelfQueryTpyeEnumExtension.cs` | 查询类型扩展。文件名中 `Tpye` 是现有拼写。 |
| `SelfQuery/SelfQueryJsonContext.cs` | 自助查询 JSON 上下文。 |
| `Localization/CoreLang*.resx` | Core 层多语言资源。 |
| `Localization/CoreLang.Designer.cs` | resx 生成的强类型资源访问器。 |

### 5.1 `GameRecord/` 战绩模型族

`GameRecord/` 约 154 个文件，绝大多数是外部 API 响应 DTO。阅读规则是：目录代表游戏/玩法，文件名代表该玩法下的一个节点。

| 文件/目录 | 作用 |
| --- | --- |
| `GameRecordClient.cs` | 战绩 API 通用客户端能力。 |
| `HoyolabClient.cs` / `HyperionClient.cs` | HoYoLAB / 米游社客户端实现。 |
| `GameRecordRole.cs` / `GameRecordUser.cs` / `GameRecordIndex.cs` | 用户、角色、战绩首页模型。 |
| `GameRecordJsonContext.cs` | 战绩 JSON 源生成上下文。 |
| `DeviceFpResult.cs` | 设备指纹接口结果。 |
| `BH3/DailyNote/*` | 崩坏3实时便笺模型：日常、战场、乐土、深渊等。 |
| `Genshin/DailyNote/*` | 原神实时便笺：树脂、每日委托、派遣、参量质变仪、魔神任务进度。 |
| `Genshin/SpiralAbyss/*` | 深境螺旋模型：层、间、战斗、角色、怪物、排行。 |
| `Genshin/ImaginariumTheater/*` | 幻想真境剧诗模型：详情、角色、buff、敌人、轮次、统计、档期。 |
| `Genshin/StygianOnslaught/*` | 幽境危战模型：挑战、战斗、怪物、标签、最佳记录、档期。 |
| `Genshin/TravelersDiary/*` | 旅行札记模型：日/月数据、详情、汇总、奖励项、原石统计。 |
| `StarRail/DailyNote/*` | 崩铁实时便笺：开拓力、派遣等。 |
| `StarRail/ForgottenHall/*` | 忘却之庭模型：层详情、节点、角色、meta。 |
| `StarRail/PureFiction/*` | 虚构叙事模型：层详情、节点、buff、meta。 |
| `StarRail/ApocalypticShadow/*` | 末日幻影模型：boss、buff、节点、层详情、meta。 |
| `StarRail/SimulatedUniverse/*` | 模拟宇宙模型：记录、角色、祝福、奇物、基础统计。 |
| `StarRail/TrailblazeCalendar/*` | 开拓月历模型：日/月数据、详情项、汇总、分组。 |
| `StarRail/ChallengePeak/*` | 差分/峰值类挑战模型：boss/mob/角色/记录/group。 |
| `ZZZ/DailyNote/*` | 绝区零实时便笺：电量、活跃、刮刮卡、录像店、周常、月卡。 |
| `ZZZ/ShiyuDefense/*` 和 `V2/*` | 式舆防卫战模型：节点、怪物、buff、层详情、评分、V2 分层。 |
| `ZZZ/DeadlyAssault/*` | 危局强袭战模型：boss、buff、节点、总信息。 |
| `ZZZ/InterKnotReport/*` | 绳网月报模型：收入组件、月数据、详情项、角色信息、汇总。 |
| `ZZZ/ThresholdSimulation/*` | 临界/阈值模拟玩法模型：主/子挑战、boss、buff、详情、角色基础信息。 |
| `ZZZ/UpgradeGuide/*` | 养成/升级指引图标和 item 列表。 |
| `ZZZ/GachaRecord/ZZZGachaRecord.cs` | 绝区零抽卡记录相关战绩模型。 |
| `ZZZ/ZZZAvatar.cs` / `ZZZBuddy.cs` | 绝区零角色和邦布模型。 |

## 6. `src/Starward.Language` 本地化库

| 文件 | 作用 |
| --- | --- |
| `Starward.Language.csproj` | `net10.0` 类库，配置 `Lang.resx` 生成强类型资源。 |
| `Localization.cs` | 支持语言列表，供设置页展示语言名称和 culture code。 |
| `Lang.resx` | 默认 UI 文案资源。 |
| `Lang.*.resx` | 多语言 UI 文案，例如 `zh-CN`、`ja-JP`、`ko-KR`、`de-DE`、`vi-VN` 等。 |
| `Lang.Designer.cs` | resx 自动生成的强类型访问器。 |

## 7. `src/Starward.RPC` 管理员侧车

RPC 是 `net10.0-windows` gRPC 服务，约 35 个源码文件。主应用通过命名管道连接它。它主要做安装、卸载、更新、限速、环境管理等可能需要管理员权限或不适合阻塞 UI 的任务。

| 文件/目录 | 作用 |
| --- | --- |
| `Starward.RPC.csproj` | RPC 项目，引用 gRPC、Polly、Serilog、NativeLib、ZstdSharp、Core、Setup.Core；自动包含所有 `.proto`。 |
| `Program.cs` | `RpcRunner.Run`：校验 startup magic、单实例 mutex、管理员权限、父进程生命周期；配置 Kestrel named pipe + HTTP/2 + gRPC；注册服务并映射 Env/Update/GameInstall controller。 |
| `AppConfig.cs` | RPC 侧配置：版本、管理员判断、mutex/pipe 名称、startup magic、便携模式、缓存目录、可移动磁盘检测。 |
| `RpcClientFactory.cs` | 主应用和共享方创建 gRPC client 的工厂；用 `NamedPipesConnectionFactory` 建立命名管道 HTTP/2 连接；提供 RPC 是否运行检测。 |
| `NamedPipesConnectionFactory.cs` | `SocketsHttpHandler.ConnectCallback` 的命名管道连接实现。 |
| `DriveHelper.cs` | RPC 侧磁盘辅助，与主应用 helper 类似。 |
| `Common.proto` | 通用 gRPC message，例如空消息等。 |
| `appsettings.json` | RPC 配置，主要用于日志等级等 ASP.NET Core 配置。 |
| `logo.ico` | RPC 可执行文件图标。 |
| `Properties/launchSettings.json` | RPC 本地调试配置。 |

### 7.1 `Env/`

| 文件 | 作用 |
| --- | --- |
| `Env.proto` | 环境控制 gRPC 协议：获取 RPC 信息、设置环境、设置父进程、停止 RPC。 |
| `EnviromentController.cs` | Env gRPC 服务实现。注意文件名/类名使用现有拼写 `Enviroment`。 |
| `LifecycleManager.cs` | 父进程监控和 RPC 生命周期控制，决定主进程退出后是否保活。 |
| `GCTimer.cs` | RPC 侧定时 GC。 |

### 7.2 `Update/`

| 文件 | 作用 |
| --- | --- |
| `Update.proto` | 更新 gRPC 协议。 |
| `UpdateController.cs` | 更新 RPC controller，接收主应用请求。 |
| `UpdateService.cs` | 更新实现：下载、替换、安装/便携更新相关逻辑。 |
| `UpdateState.cs` | 更新状态枚举。 |

### 7.3 `GameInstall/`

| 文件 | 作用 |
| --- | --- |
| `GameInstall.proto` | 游戏安装 gRPC 协议：同步任务、进度流、开始/暂停/停止、限速、卸载。 |
| `Sophon.proto` | Sophon 下载/manifest 相关协议定义。 |
| `GameInstallController.cs` | 安装 gRPC controller，把请求转给 service。 |
| `GameInstallService.cs` | 安装任务核心调度：下载、解压、校验、写入、进度、状态机。当前工作区中已有未提交修改。 |
| `GamePackageService.cs` | RPC 侧包信息解析/获取，支持 HoYoPlay/Hypergryph 等包元数据。当前工作区中已有未提交修改。 |
| `GameUninstallService.cs` | 游戏卸载逻辑。 |
| `GameInstallHelper.cs` | 安装辅助：文件操作、校验、解压、硬链接等。 |
| `GameInstallContext.cs` | 安装任务上下文，以及和 proto DTO/request 的转换。 |
| `GameInstallFile.cs` | 安装文件、压缩包、chunk、patch 等内部模型。 |
| `GameInstallOperation.cs` | 安装操作枚举，例如安装/更新/修复等。 |
| `GameInstallState.cs` | 安装任务状态枚举。 |
| `GameInstallDownloadMode.cs` | 下载模式枚举。 |
| `FileSliceStream.cs` | 只读取大文件某个片段的 stream。 |
| `FileCombinedStream.cs` | 把多个 stream/文件片段组合成连续读取流。 |
| `DiffMap.cs` | 差分 patch map、HDiff 文件描述。 |
| `PkgVersionItem.cs` | 包版本和黑名单 item 模型。 |
| `PredownloadFile.cs` | 预下载文件模型。 |

## 8. `src/Starward.Setup.Core` 更新/发布共享模型

| 文件 | 作用 |
| --- | --- |
| `Starward.Setup.Core.csproj` | 多目标 `netstandard2.0;net10.0`，用于运行时和构建工具共享。 |
| `InstallType.cs` | 安装类型枚举，例如 portable 等。 |
| `ReleaseClient.cs` | 获取 release/version/manifest 信息的 HTTP client。 |
| `ReleaseInfo.cs` | 发布信息模型：版本、架构、整包、差分包等。 |
| `ReleaseManifest.cs` | 文件 manifest、hash、patch 信息模型。 |
| `ReleaseJsonContext.cs` | release JSON 源生成上下文。 |
| `JsonStringIgnoreCaseEnumConverter.cs` | 大小写不敏感枚举 JSON 转换器。 |
| `Github/*` | GitHub release/asset/author/uploader/markdown request 模型和上传辅助，服务发布链。 |

## 9. `src/Starward.Setup.Build` 发布构建工具

| 文件 | 作用 |
| --- | --- |
| `Starward.Setup.Build.csproj` | 命令行工具项目，引用 System.CommandLine、Polly、Hashing、ZstdSharp、Setup.Core。 |
| `Program.cs` | 注册 `pack`、`diff`、`release` 三组命令。 |
| `PackCommand.cs` | 扫描构建产物，生成整包 manifest/压缩或分离文件。 |
| `DiffCommand.cs` | 根据新旧版本产物生成差分 patch。 |
| `ReleaseCommand.cs` | 生成 release info JSON，并关联整包/差分包。 |
| `Properties/launchSettings.json` | 本地调试命令行配置。 |

## 10. `src/Starward.Launcher` C++ 外层启动器

| 文件 | 作用 |
| --- | --- |
| `Starward.Launcher.vcxproj` | C++ 启动器项目。 |
| `Starward.Launcher.vcxproj.filters` | Visual Studio 文件分组。 |
| `Starward.Launcher.cpp` | 外层 `Starward.exe`。读取 `version.ini` 中的 `exe_path`，启动实际 `app-{version}/Starward.exe`；找不到配置时扫描最新 app 目录；启动后清理旧 `app-*` 目录；找不到程序时弹窗引导到 GitHub 下载。 |
| `INIReader.h` | 简单 INI 读取器，用于解析 `version.ini`。 |
| `Starward.Launcher.rc` | Windows 资源脚本，包含图标/版本资源。 |
| `resource.h` | 资源 ID 头文件。 |
| `logo.ico` | Launcher 图标。 |

## 11. 生成目录和不应逐文件维护的内容

| 目录/文件族 | 说明 |
| --- | --- |
| `bin/` / `obj/` | .NET/MSBuild 生成输出和中间文件，不应手工编辑。 |
| `.git/` | Git 内部数据库。 |
| `node_modules/` | npm 安装输出。 |
| `*.Designer.cs` | resx 自动生成文件，通常通过编辑 `.resx` 间接更新。 |
| `*.g.cs` / XAML generated files（若出现在 `obj/`） | XAML/编译器生成文件。 |
| `.pi/project/tasks/*` | Trellis 任务材料；本报告也在这里。 |

## 12. 常见修改该去哪里

| 需求 | 首选位置 |
| --- | --- |
| 新增一个游戏/区服入口 | `Starward.Core/GameBiz.cs`、`HoYoPlay/GameId.cs`、`Features/GameSelector`、`Features/GameFeatureConfig.cs`，必要时加资源图。 |
| 新增/调整游戏安装下载 | 主应用 UI 在 `Features/GameInstall`，真正安装逻辑在 `Starward.RPC/GameInstall`，包元数据模型在 `Starward.Core/HoYoPlay` 或 `Hypergryph`。 |
| 改游戏启动行为 | `Features/GameLauncher/GameLauncherService.cs` 和 `GameLauncherPage.xaml.cs`。 |
| 改设置项 | `AppConfig.Setting.cs` 定义持久化属性，`Features/Setting/*` 提供 UI。 |
| 改数据库结构 | `Features/Database/DatabaseService.cs` 的迁移 SQL 和 Dapper mapper。 |
| 改抽卡记录 | Core client/model 在 `Starward.Core/Gacha`，UI/service 在 `Features/Gacha`。 |
| 改战绩展示 | API DTO 在 `Starward.Core/GameRecord`，页面在 `Features/GameRecord`。 |
| 改更新/发布 | 运行时更新在 `Features/Update` + `Starward.RPC/Update`，发布产物在 `publish.ps1`、`metadata.ps1`、`Starward.Setup.Build`。 |
| 改本地化文案 | UI 文案在 `src/Starward.Language/Lang*.resx`，Core 文案在 `src/Starward.Core/Localization/CoreLang*.resx`。 |
| 改 URL 协议 | `docs/UrlProtocol.md` 和 `Features/UrlProtocol/UrlProtocolService.cs`。 |

## 13. 工程原则观察

* KISS：仓库按“UI 主应用 / Core 模型 API / RPC 高权限任务 / Setup 发布链 / Launcher 外壳”分层，职责边界清楚。
* DRY：跨 UI 的服务通过 `AppConfig.ServiceProvider` 注册复用；大量 XAML 转换器、Helper、Core DTO 避免页面内重复解析。
* SOLID：服务类一般承担单一业务域，Core client 与 UI service 分离，RPC controller 与 RPC service 分离。
* YAGNI：纯 API 响应类大多保持简单 DTO，不强行抽象复杂继承树。

## 14. 当前工作区注意事项

本次分析没有修改产品代码。开始分析时工作区已存在未提交业务改动，主要集中在：

* `src/Starward.RPC/GameInstall/*`
* `src/Starward/Features/GameInstall/*`
* `src/Starward/Features/GameLauncher/*`
* `src/Starward/AppConfig.ServiceProvider.cs`
* `src/Starward/Assets/Image/bg_arknights.png`
* `src/Starward/Assets/Image/thumbnail_arknights.jpg`
* 新增 `src/Starward.Core/Hypergryph/`

这些看起来与明日方舟/Hypergryph 下载支持相关，不属于本报告的代码修改范围。
