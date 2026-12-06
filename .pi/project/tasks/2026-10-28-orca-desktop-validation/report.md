# Orca 桌面测试结果

## 范围与候选

- 测试日期：2026-10-28（本机 +08:00）。主人授权准备清单并执行桌面测试。
- 源码：`ef3020f7e076da47d99365ab194ca27cff745959`；源码、`global.json`、构建脚本保持原样。
- 候选：当前源码临时编译的 Debug x64，程序显示版本 `1.0.0`。该版本来自开发项目默认值，源码归属以本次编译链路和 `candidate-manifest.json` 为准。
- 路径：`local-data/desktop-validation/2026-10-28/runtime/app/Starward.exe`；独立数据库位于同级 `runtime/data/`，初始为空。真实账号数据库保持原位。
- 固定磁盘便携模式仍使用 `%LocalAppData%/Starward` 缓存、WebView2 数据及日志；此次为数据库隔离，缓存共享。启动与导航会写入独立配置/数据库，并自动加载公共公告、图片等资源。
- 桌面提供器：`orca-computer-use-windows`。使用原生 PowerShell 调用 Orca，UI Automation 辅助获取控件边界/启用状态，实际点击与导航通过 Orca 执行；每次动作后复读控件树，关键结果保存截图。
- 尺寸覆盖：1800×1014 和 2550×1400 物理像素，DPI=144（150%）。更小窗口、其他 DPI、键盘完整可达性保持未验。

## 结果

清单共 18 项：**10 通过、3 失败、1 部分阻塞、4 暂缓**。失败项对应 **2 个独立缺陷**；详见 `checklist.md`。

已观察通过：

- 当前源码可启动并由 Orca 读取 WinUI 主窗口，标题栏、主导航、文本可读。
- 加宽窗口后，明日方舟/终末地官服和 B 服均可选择；区服菜单仅提供官服与哔哩哔哩，两个 Global 入口隐藏。切换后游戏页面和 B 标识同步。
- 明日方舟官服/B服和终末地官服显示“安装游戏”；终末地 B 服显示“配置启动”。相关按钮均仅观察。
- 四服森空岛均显示未登录说明及“登录 / 重新登录”。终末地“角色档案”可用；协议者、实时数据、光荣之路、地区建设、地区探索、影拓丰碑、帝江号和刷新数据均禁用。
- 终末地 B 服启动器与森空岛往返两轮后，未登录状态稳定。
- 明日方舟官服和终末地官服/B服记录页显示“没有抽卡记录”。明日方舟 B 服隐藏“更新记录”，显示“当前游戏暂未验证官方在线同步接口，请先使用导入功能查看本地抽卡记录。”
- 应用关于、常规、下载设置页可打开和返回，关于页显示 `1.0.0`；设置项保持原值。

### BUG-01：默认窗口下鹰角游戏卡片不可见（高优先级）

- 实测步骤：将窗口设为 1800×1014、144 DPI → 打开顶部游戏选择器 → 查看最右侧游戏 → 在选择器区域向右、向下滚动。
- 实际：只看到前面的米家游戏，明日方舟及终末地位于裁切区域。两卡 UIA `IsOffscreen=true`、边界为空；向右/向下滚动后仍保持相同状态，未发现可用横向滚动。2550×1400 窗口可见并能选择两卡。
- 影响：默认窗口下通过鼠标进入鹰角功能受阻，用户需要先加宽窗口。
- 静态线索（后续修复时校正尺寸）：`src/Starward/Features/GameSelector/GameSelector.xaml:120-133` 使用横向 StackPanel、卡片宽度192 DIP和间距16 DIP，8卡至少约1648 DIP；当时外部ScrollViewer未显式启用横向滚动。
- 证据：`59-default-selector.png/json`、`60-overflow-measured.json`、`60-scroll-patterns.json`、`61-selector-right-result.json`、`61-selector-down-result.json`、`21-wide-window.png`、`22-ark-menu.png`。
- 本轮状态：已复现，仅记录。后续外层横滚配置曾补充并通过中间编译，随后主人反馈仍无法滚动；卡片行现已转入独立横向视口并补齐普通滚轮交互，见 [横滚补充修复任务](../2026-10-28-game-card-horizontal-scroll/task.md)。运行时桌面复测待验，原测试观察保持历史状态。

### BUG-02：终末地官方视频资源反序列化失败（中优先级）

- 实测路径：进入终末地官服启动器并往返加载页面；测试进程日志记录 3 次相同警告。
- 原始错误：`System.Text.Json.JsonException: The JSON value could not be converted to System.String. Path: $.data.list[0].content.video`；内部错误为 `Cannot get the value of a token type 'StartObject' as a string.`
- 静态线索：`src/Starward.Core/Hypergryph/HypergryphLauncherContent.cs:140-141` 将 `GryphlineOfficialVideoContent.Video` 声明为 `string?`；本次实际响应中该位置为对象。`BackgroundService.cs:208-220` 的官方视频加载路径记录该警告。
- 影响：该次官方视频列表加载失败；公告卡片和主页面仍可使用。对象的完整字段及兼容范围尚待后续取证，本轮未新增请求抓取完整响应。
- 证据：`66-session-log-summary.json`、`67-warning-types.json`、`72-asset-warning-details.txt`，以及 `40-endfield-cn-launcher.png/json`。
- 本轮状态：运行时故障与模型类型冲突已确认。后续主人已授权修复，已删除无消费者的 `content.video` DTO映射且中间编译通过，保持 `cover.url` / `preview.url` 背景路径；真实HTTP加载和播放待验，见 [修复任务](../2026-10-28-fix-desktop-validation-bugs/task.md)。

## 工具与异常边界

- Orca 部分图像元素点击报告 `invalid_coordinates`；动作返回成功亦可能保持原页面。通过新鲜树、实际可见边界、控件二级 `Select` 和窗口内坐标完成其余用例，以动作后的页面确认结果。工具失败记录保存在证据目录，未计入产品缺陷。
- 一次 Escape 操作后窗口暂时未被 Orca 枚举到；进程仍为同一 PID，重新激活同一候选后恢复原窗口。该事件归因未定，暂不升级为产品崩溃。
- 最终该 PID 日志统计为 3 条 WARN、0 条 EROR/FATL，3 条 WARN 均为 BUG-02。会话中未观察到进程崩溃；日志稀疏及上述短暂无窗口事件限制了稳定性结论。
- UI-04 的未安装态主要按钮已核对；已安装游戏的定位、修复/预下载能力、安装后状态及文件效果保留阻塞，避免以未安装态替代完整流程。
- AUTH-01/DATA-01/DATA-02/WRITE-01 保持暂缓：扫码、真实资料、协议者筛选、混合绑定、安装更新、启动游戏、区服文件覆盖、游戏设置及真实记录写入均未执行。

## 编译准备与检查

1. 标准 `dotnet build src/Starward/Starward.csproj -p:Platform=x64 -v:minimal --no-restore` 因 SDK 锁定 `10.0.203` 缺失而失败。
2. 使用已安装 `10.0.301` 的 `MSBuild.dll` 及本地 NuGet 缓存离线恢复，Core/Language/RPC 通过，UI 初次因 Windows SDK 注册表路径缺失及 XAML 编译退出而失败。
3. 显式指定本机缓存元数据后，临时 UI 编译及 XAML 通过，`BuildExitCode=0`；保留 CS0162 和 IL2026/IL2087 等警告。成功命令为：

   ```powershell
   & 'C:/Program Files/dotnet/dotnet.exe' `
     'C:/Program Files/dotnet/sdk/10.0.301/MSBuild.dll' `
     'src/Starward/Starward.csproj' -t:Build -p:Platform=x64 `
     '-p:CsWinRTWindowsMetadata=C:/Users/Muelsyse/.nuget/packages/microsoft.windows.sdk.net.ref/10.0.26100.57/winmd' `
     -v:minimal
   ```

4. 此次仅为桌面验证准备 Debug 候选；完整 `build.ps1` 打包、Release/修剪结果、ContractTests 等自动化测试保持未执行。
5. 截图/窗口树/日志均在 Git 忽略目录 `local-data/desktop-validation/2026-10-28/`；项目资料仅保存脱敏结论与相对证据文件名。
6. 收尾 `git diff --check` exit 0；源码、`global.json`、`build.ps1` 差异为空；`git check-ignore` 确认候选清单被忽略。新任务三份 Markdown 行尾检查、清单18项状态计数和9份关键证据存在性检查通过。已有 `.gitignore` 存在 LF→CRLF 提示。

## 后续顺序

负责人：主会话。主人已授权源码修复，两项改动及中间编译完成；后续行为复测按授权安排，原清单状态保留为本轮历史结果。

1. BUG-01 按1800×1014、144 DPI复验横向滚动、卡片点击与四服切换。
2. BUG-02 复验真实接口加载日志与预览视频背景；当前播放路径只消费Cover/Preview，完整 `content.video` 对象结构保持未知。
3. 账号相关用例依赖主人扫码和相应授权；真实安装/更新与写入用例另行安排。
