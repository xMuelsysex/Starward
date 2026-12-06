# HoYoShade-Hub 原生模块集成

## 目标与决策

- 主人要求将 `DuolaD/HoYoShade-Hub` 仓库内容加入当前Starward。先核对该仓库的特有功能、许可证、运行时依赖与本项目扩展入口，再确认有歧义及涉及系统副作用的集成范围。
- 已读取中文README及LICENSE。该项目本身基于Starward二次开发，仓库MIT许可证要求保留版权与许可；README另引用用户协议。框架、运行时二进制、插件、字体等各自许可仍需逐项核对。
- 外部仓库参考版本：`92fd08aa006e3da87526059f5bde162f08969d9e`（2026-10-03）。研究副本由fetch_content取得；GitHub REST目录请求遇到匿名限流，改为读取已取得的本地副本。
- 主人已通过结构化问题选择原生着色器模块。采用原生ShadePage与ShadeService，管理离线导入的HoYoShade组件版本、预设、ReShade DLL、备份恢复及逐GameBiz启动联动。当前Starward品牌、数据体系与鹰角能力保持原样。
- 组件/档案唯一来源为UserDataFolder/Shade；组件导入为新版本目录，旧版本和用户预设保持原位。每个游戏的配置独立保存，部署副本为可再生成运行输出。离线运行，运行时和着色器素材由主人提供，不在应用内下载第三方可执行内容。
- 上游inject.exe可能终止同名进程、修改游戏ReShade.ini、清理游戏根目录部分着色器文件并修改DLL权限；按游戏启用与每次启动前明确告知和确认。编写联动代码不授权本会话执行上述行为；本轮不执行外部程序、不启停游戏、不提权或修改系统安全配置。
- Starward不整体强制提权；运行时按当前用户权限执行，进程权限不足清晰报错。对照上游READY协议编排等待，失败终止该次联动，现有正常启动路径在未启用时保持原样。
- 现有森空岛、选择器、艺术字/渠道图标、视频DTO修复和资料迁移改动保持原样。无提交、推送或部署；本轮不新增或运行测试。

## 计划

1. 核对外部功能/许可与Starward扩展点，确认原生集成方式（完成）。
2. 增加本地组件/预设/备份服务及参数文件，保留MIT来源（完成）。
3. 接入原生页面、游戏能力导航和已启用游戏的启动编排（完成）。
4. 离线独立目录UI/XAML编译、静态复核与规范/流水收尾；不写或运行测试（完成）。

## 验证记录

- 当前Starward位于main，领先本地origin/main四个提交；工作区存在本会话先前变更。未联网刷新Starward远端。
- 外部项目同为.NET 10、WinUI，命名空间、Assets包、启动/更新源与本项目不同；整体覆盖会涉及大量既有功能与身份配置。
- README明确项目尚未完整开发，部分文本与实际功能可能不同。用户可见能力以本次源码读取为依据。
- 外部运行时源码参考 `DuolaD/HoYoShade` 的 `379a30319e7a7f8480b20d013d4ca30b23ce021b`。已静态确认 `INIBuild.exe` 配置生成、`FileList.txt` 布局和 stderr 的 `HOYOSHADE_READY:9999` 就绪协议；READY表示开始等待游戏进程，效果加载由外部运行时负责。
- 初始两次构建报告 `XamlCompiler.exe` MSB3073/exit 1，旧output.json保持上次编译时间，不能用作本次诊断。将 `IsEnabled` 从非Control的StackPanel移到ScrollViewer后重新编译通过；直接重放编译器的请求另有工具超时，未作为成功证据。
- PowerShell执行开发期 `.ps1` 文件曾受本机执行策略阻止；执行策略保持原样，改用原生 `powershell.exe -NoProfile -NonInteractive -Command` 运行同一编译命令。
- 最终Debug x64 UI/XAML中间编译：2026-10-29 04:23:57 +08:00，exit 0，0条error、70条warning（CS0162×2、IL2026×65、IL2087×3）。命令如下：

  ```powershell
  & 'C:/Program Files/dotnet/dotnet.exe' `
    'C:/Program Files/dotnet/sdk/10.0.301/MSBuild.dll' `
    'src/Starward/Starward.csproj' -restore -t:Build -p:Platform=x64 `
    '-p:RestoreSources=C:/Users/Muelsyse/.nuget/packages' `
    '-p:CsWinRTWindowsMetadata=C:/Users/Muelsyse/.nuget/packages/microsoft.windows.sdk.net.ref/10.0.26100.57/winmd' `
    '-p:OutDir=D:/github/Starward/local-data/desktop-validation/2026-10-29/hoyoshade-integration/app/' `
    -verbosity:minimal
  ```

- 编译日志及退出码分别为忽略目录中的 `final-ui-build.log`、`final-ui-build-result.json`；候选exe/dll/pri、参数文件、MIT声明及生成的ShadePage绑定/XBF均存在。程序集时间晚于最终源码，已有运行窗口保持原样，候选未启动。
- 独立静态核验后补齐：暂存导入完成后发布组件、纳管自选DLL及备份引用、按会话生成绝对路径运行副本、提前核对组件FileList、游戏启动前失败恢复INI并保留恢复异常、Information级运行日志。原有两参数启动API继续保留；新增确认参数由启动页传入。
- 阅读既有ContractTests后保持文件原样。其中按字符串截取旧async方法签名的断言待后续同步；可调用的旧API仍可用。探子曾将普通类分号语法报告为编译错误，该意见未构成此次编译失败证据；最终源码使用类体且编译通过。
- 新增 `Features/Shade/` 六个源码文件、根目录 `shade.config.json` 和MIT声明；现有文件改动集中在DI、主导航、游戏页面能力、启动页/服务与参数复制规则。使用说明为 `docs/HoYoShade.md`；工程契约为 `.pi/project/spec/backend/hoyoshade-integration.md`。
- 最终 `git diff --check` exit 0，现有LF→CRLF提示保留；SDK锁定、构建脚本、ContractTests和暂存区保持原样。新增参数JSON、页面XAML和csproj XML解析通过；任务/spec/索引/流水/使用说明/许可入口行尾检查通过，抽查5处新引用可解析，编译证据被Git忽略。源码范围已逐项列出，与本轮接点及此前工作区改动一致。

## 结论

原生着色器模块的源码接入、UI/XAML中间编译、使用说明与集成规范已完成，未提交。入口按根参数开放原神、星穹铁道、绝区零、崩坏3；鹰角、森空岛、品牌和已有真实数据保持原样。

候选：`D:/github/Starward/local-data/desktop-validation/2026-10-29/hoyoshade-integration/app/Starward.exe`。此目录为独立编译输出，启动数据目录沿用现有AppConfig流程；本轮未配置或启动测试数据。查看新版需主人先关闭旧程序，避免单实例激活旧窗口。

第三方运行时和素材由主人提供，更新通过本地ZIP导入。管理目录和ReShade.ini恢复边界已明示，运行副本、导入失败目录及恢复前目录副本保留，可能占用较大磁盘空间。

实际导入/恢复、外部运行时、提权、注入和真实游戏联动均未执行；未新增或运行任何测试，未完整打包。运行时/权限/游戏版本/其他架构的兼容性保持待验；ReShade及附加素材/二进制仍受各自许可与游戏服务条款约束。
