# Orca 桌面测试

## 目标与决策

- 主人明确授权自行准备测试清单，并依据清单使用桌面控制测试 Starward。范围为当前源码的导航、区服入口、未登录状态、记录空态、模块启用状态及布局。
- 源码 `ef3020f7e076da47d99365ab194ca27cff745959`。原生 PowerShell 执行本地命令，Orca Windows provider 操作桌面，UI Automation 辅助读取边界/启用状态。
- 仓库起初无可执行候选，标准 SDK 10.0.203 缺失；显式使用本机 SDK 10.0.301 与缓存 Windows 元数据准备 Debug x64。源码、SDK锁定、注册表、构建脚本保持原样。
- 临时程序及空数据库位于忽略的 `local-data/desktop-validation/2026-10-28/runtime/`。便携配置指向独立数据目录，缓存/WebView2/日志仍共享 `%LocalAppData%/Starward`；页面自动加载公共资源。真实数据库保持原位。
- 扫码登录、安装更新、启动游戏、区服文件覆盖、游戏设置及真实记录写入保持暂缓。源码修复、提交、推送、发布、部署另行授权。

## 计划

1. 核对规范、候选与数据路径（完成）。
2. 保存 `checklist.md`，列明前置、操作、期望和状态（完成）。
3. Orca 逐项操作，动作后复读控件树、截图，日志按测试 PID 检查（完成）。
4. 保存脱敏报告与后续缺陷，定点更新现有环境/桌面验证规范、日志和索引（完成）。
5. 回读检查证据引用、计数及差异范围，执行 `git diff --check`（收尾检查结果见下）。

## 验证记录

- Orca `capabilities`、`list-apps`、`list-windows`、`get-app-state`、截图、点击及控件 `Select` 均有实际执行；provider 为 `orca-computer-use-windows`。
- 标准快速编译因锁定 SDK 缺失失败；第一次显式离线 MSBuild 因 Windows SDK 注册表路径与 XAML 退出失败。后续显式 `CsWinRTWindowsMetadata` 指向缓存 winmd，UI/XAML 编译成功，`BuildExitCode=0`。保留 CS0162、IL2026/IL2087 等警告。
- 候选信息：Debug x64，显示版本1.0.0，PID 28064，HWND 1575578，144 DPI；窗口覆盖1800×1014及2550×1400物理像素。命令与归属见 `report.md` 和本地 `candidate-manifest.json`。
- 清单18项：10通过、3失败、1部分阻塞、4暂缓。失败对应2个独立缺陷：默认窗口游戏选择器裁切鹰角卡；终末地视频 `content.video` 对象按字符串解析失败。
- 关键通过：加宽后四服切换、四服森空岛未登录、终末地模块/刷新禁用、记录空态及明日方舟B服同步提示、两轮导航、设置/关于返回。
- PID日志统计：3条 WARN（同一视频解析问题）、0条 EROR/FATL；未观察到进程崩溃。一次短暂无窗口事件经同候选激活后恢复，归因未定，保留证据。
- 自动化测试、完整 `build.ps1` 打包、Release/修剪、账号扫码、真实资料筛选、混合绑定及真实写入均未执行。
- 原始截图、窗口树、工具错误、编译日志和运行数据库保持在忽略的 `local-data/desktop-validation/2026-10-28/`；项目资料保存脱敏记录。
- 收尾静态检查：`git diff --check` exit 0（已有 `.gitignore` LF→CRLF 提示）；`git diff --name-only -- src global.json build.ps1` 为空；`git check-ignore` 确认候选清单被忽略。新任务三份 Markdown 无行尾空白，18项状态计数匹配，抽查9份关键证据均存在。首次统计命令因正则转义失败，改用明确前缀后检查通过。

## 结论

桌面测试执行完成，结果见 `report.md` 和 `checklist.md`；当轮确认2个缺陷且保持源码原样，账号/写入用例按清单暂缓。临时程序、数据与证据保留原位。后续主人已授权修复，两项源码改动与中间编译完成，行为复测待验；后续状态由 [修复任务](../2026-10-28-fix-desktop-validation-bugs/task.md) 记录。
