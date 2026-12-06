# HoYoShade-Hub 功能接入核对表

基线：HoYoShade-Hub `92fd08aa006e3da87526059f5bde162f08969d9e`；运行时源码／协议参考 `379a30319e7a7f8480b20d013d4ca30b23ce021b`。核对日期：2026-10-29。

## 2026-10-30 审计勘误

本表保留 2026-10-29 的历史功能组盘点。[后续静态对照审计](../2026-10-30-hoyoshade-comparison-audit/report.md)确认了本地区服入口、预设另存回写、启动参数、组件选择及其他能力差异；“全功能等价”的结论需收紧为“主要入口覆盖，存在已列缺口，真实行为待验”。后续已授权完整 x64 Release 构建与便携 ZIP 成功，具体证据见[打包记录](../../../tasks/2026-10-29-release-repackage/task.md)；审计时本地包包含尚未进入远端提交的 Shade 内容。

原状态口径：**源码接入**表示当时已实现对应页面、服务及主要调用代码；**编译通过**表示本地Debug x64 UI/XAML候选已生成。下表为历史盘点，实际可达性和语义差异以审计报告为准。所有功能的真实运行验证均保持未执行，其他架构、测试及发布另行授权。

| 顺序 | 功能组 | 源码接入与证据 | 适配及未验边界 |
| --- | --- | --- | --- |
| 1 | 首次初始化、组件安装状态 | `ShadePage.xaml`安装页的欢迎卡片、一键安装、已安装状态；`QuickSetupAsync`串联稳定框架和可下载清单项 | 采用Starward原生页内流程；上游独立向导布局未逐像素复刻。无地址/手动获取组件保留在自动操作之外 |
| 2 | HoYoShade/OpenHoYoShade及正式/预览版本 | `ShadeSettings.Frameworks`、`GetReleasesAsync`、`InstallFrameworkAsync`、框架选择与本地ZIP入口；按框架匹配资产，HoYoShade排除OpenHoYoShade | 同一GameBiz绑定一个明确组件版本；端点、压缩包布局及实际双框架兼容性待验 |
| 3 | 多下载源、进度/速度、取消/续传 | `ShadeNetworkService`标准HTTP Range/If-Range、ECH头部校验、实时文件进度；根参数四个源；页面取消/离页取消及发布前检查 | 续传依赖服务器校验标识和范围支持。失败/取消保留部分文件；解压和复制在文件边界响应取消，实际断线续传待验 |
| 4 | 基础/全量/自选效果与Addon、本地资源 | `GetCatalogAsync`解析两份上游INI，`DerivePackage`处理效果/Addon和文件归属；UI包选择/效果选择/ZIP/目录导入 | 选择同时安装到两个框架时，另一框架使用最近安装版本。按目标分别发布，后续失败时先前成功版本保留；真实清单与包内容待验 |
| 5 | 版本、空间占用、卸载/重置 | `GetPackageStatus`、`RemovePackageAsync`、`RemoveEffectsAsync`、`ResetRuntimeConfigAsync`；ReShade版本查询/标准和Addon版安装包提取 | 框架卸载要求解除引用；移除效果生成新版本；重置只覆盖受管会话根INI。实际删除/归属与恢复待验 |
| 6 | 预设覆盖/保留/版本目录 | `ApplyPresetPolicy`，UI明确策略；用户副本独立、包预设启动时转用户副本；`SaveSessionPreset`按捕获的修改时间处理回写 | 并行编辑冲突保留会话并记日志；应用需保持运行。组件更新选择与区服保存分别操作，运行回写待验 |
| 7 | 截图自动收集与目录监视 | `GetScreenshotDirectories`、`ShadeScreenshotDirectoryMessage`、`ScreenshotPage`历史枚举/新目录订阅/文件监视，完整路径去重 | 识别受管会话的ScreenShot和旧Screenshots；外部独立安装仍可用原有自选截图目录。实际截图/同名/离页行为待验 |
| 8 | 独立注入、自定义进程、游戏/插件/外部组合 | `ShadeLaunchMode`六种模式、`ShadeLaunchResult`、`ShadeLaunchService`与`GameLauncherService`；关闭联动沿用普通游戏启动 | READY仅指等待目标。直接游戏跟踪PID；插件/外部等待实际游戏；独立/自定义尽力观察目标。权限/目标匹配/实际效果待验 |
| 9 | 摄影插件绑定/解绑/打开/启动 | `ShadeToolService.GetPluginExecutable`、页面绑定操作、原神client.exe/绝区零loader.exe；插件独立及组合启动 | 非Beta范围；仅插件模式由插件自管，无着色器会话。第三方插件未附带、未执行，实际联动待验 |
| 10 | 配置/Cookie清理、手动/定时校时 | `ResetPluginAsync`按白名单文件删除；NTP/HTTP查询/偏差、Windows校时API、独立开始/停止按钮、离页取消 | 目录型清理目标明确报错，保持内容原位；校时需权限和确认。实际文件删除、时间修改均未执行 |
| 11 | 本地/网络诊断、复制与ZIP导出 | `BuildReportAsync`采集系统/硬件/游戏/框架/近期日志；显式网络诊断、剪贴板、报告+日志ZIP | 实现本机状态报告，网络/日志可能含私人信息，分享前检查；真实报告采集、网络请求与导出待验 |
| 12 | 应用级DoH/代理、源延迟、速度、ECH | `ShadeNetworkOptions`、`network.json`、8个DoH提供商、代理/自定义源、请求/源探测、ECH curl选择和进度 | 系统代理/DNS保持原样；标准代理与本地DoH互斥，ECH需外部支持该能力的curl。真实端点与curl支持待验 |
| 13 | 启动更新提示及入口联动 | `MainView.Loaded → CheckShadeUpdatesAsync → GetAvailableUpdatesAsync`比较已装稳定版并提示；按钮进入ShadePage | 保存启用偏好后生效，每个MainView实例检查一次；默认关闭。查询失败明确报告，更新不自动安装；实际版本提示待验 |

## 编译证据

上述源码和界面共同包含在 `final-build-3` 候选：2026-10-29 19:43:15 +08:00，exit 0，0 error，70 warning（CS0162×2、IL2026×65、IL2087×3）。证据位于Git忽略目录 `local-data/desktop-validation/2026-10-29/hoyoshade-full-parity/`；完整命令及修复过程见 [任务记录](./task.md)。

候选：`D:/github/Starward/local-data/desktop-validation/2026-10-29/hoyoshade-full-parity/app/Starward.exe`。配置、MIT声明和页面绑定资源随候选生成；本轮未启动。

## 复用与恢复边界

- 当前Starward已有游戏管理、截图浏览/录像/背景、时长和全局唤起快捷键，继续复用；不复制一套上游同源实现。
- 原生组件/预设/游戏INI备份保持可用源码。管理恢复保留原目录、校验引用并关闭恢复后的联动；原始离线任务保留历史范围。
- 真实运行时由下载/本地文件提供，适用各自许可。上游可终止同名进程、清理DLL/addon/着色器、改写INI及权限；自动回滚只覆盖游戏ReShade.ini，其他文件/权限另行备份。
- 当前矩阵覆盖已盘点的上游特色功能组，桌面布局、在线服务、安装及运行效果保持待验；编译结果与功能实测分别取证。
