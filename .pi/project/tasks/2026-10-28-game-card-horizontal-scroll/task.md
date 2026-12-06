# 游戏卡片横向滚动补充修复

## 目标与决策

- 主人反馈“给这些游戏加上横向滚动，现在还是滚动不了”，本轮补齐游戏卡片行的横向滚动交互。
- 上一轮仅为包住卡片与统计区域的外层ScrollViewer开启横滚，未提供普通竖轮到横向偏移的处理；静态代码确认该交互缺口。父容器为有限宽Grid，当前运行时Viewport与事件路由未复现；入口检查时无Starward进程，无法确认主人刚使用的二进制归属。
- 卡片行与统计区域分置于有限宽Grid的Auto/*两行：卡片使用独立横向ScrollViewer、禁用纵滚；统计区保留横/纵滚动。避免在可横滚外层内嵌横滚，造成无限宽测量及视口约束不清。
- 在卡片ItemsControl命中区处理PointerWheelChanged：普通竖轮负值向右、正值向左，以现有滚轮delta计算目标偏移，限制在合法滚动范围，实际发起横移时标记Handled。原生横向轮事件交给ScrollViewer；到达边界/无横溢出时继续原有路由。
- 源码仅修改 `GameSelector.xaml` 和 `GameSelector.xaml.cs`。保留上轮视频DTO修复和工作区资料迁移；两处目标文件中已有差异属于本会话已知改动，无新增冲突；无分支/提交/推送操作。
- 本轮只执行离线中间编译与静态检查；不写、不运行测试，不启动程序、不替换旧候选及真实数据，完整打包保持未执行。

## 计划

1. 读取规范、既有修复任务、父容器与滚轮事件模式，独立静态核验（完成）。
2. 分离卡片/统计视口，补充普通鼠标滚轮的横移处理（完成）。
3. 进行离线Debug x64 UI/XAML中间编译，核对diff和范围（完成；最终静态检查记录见下）。
4. 更新UI规范及旧任务的后续入口，保留历史验证边界（完成）。

## 验证记录

- `MainWindow`/`MainView`使用Grid承载选择器，静态未见无限宽父容器。现有契约检查仅涉及顶部图标栏，读取后保持原样。
- 参考现有 `Grid_GachaStats_PointerWheelChanged` 的 `MouseWheelDelta` / `ChangeView` 模式；本轮只为卡片区普通滚轮添加横移，横向事件保留原生处理。
- 独立debugger静态确认上一轮共享滚动容器及事件缺口；未运行桌面复现。Context7首次查询返回ScrollView资料，第二次ScrollViewer专门查询超时，未将相邻控件资料当作本次运行时证据。
- 最终离线中间编译：2026-10-28 22:23:44 +08:00，BuildExitCode=0；0条error、70条warning（CS0162×2、IL2026×65、IL2087×3）。UI/XAML通过，最终日志与结果位于忽略目录 `local-data/desktop-validation/2026-10-28/game-card-scroll-compile/final-ui-build.log`、`final-ui-build-result.json`。

  ```powershell
  & 'C:/Program Files/dotnet/dotnet.exe' `
    'C:/Program Files/dotnet/sdk/10.0.301/MSBuild.dll' `
    'src/Starward/Starward.csproj' -restore -t:Build -p:Platform=x64 `
    '-p:RestoreSources=C:/Users/Muelsyse/.nuget/packages' `
    '-p:CsWinRTWindowsMetadata=C:/Users/Muelsyse/.nuget/packages/microsoft.windows.sdk.net.ref/10.0.26100.57/winmd' `
    -verbosity:minimal
  ```

- 第一次编译工具请求60秒超时，随后日志已有生成程序集尾行但退出码未取得；一次分离子进程尝试未落盘结果，未计为成功，最终前台重跑取得明确exit 0。
- 独立静态复核未见确定阻塞；ItemsControl透明背景覆盖卡片间隙，处理器挂在子内容层以先于ScrollViewer默认处理接收竖轮，横向轮交由原生处理。实际事件路由与触控板仍待验证。
- `git diff --check`通过（已有 `.gitignore` LF→CRLF提示）；本轮修改仅选择器XAML/代码后置，源码总diff为3文件36行新增/12行删除，含保留的上轮视频DTO改动。`global.json`、`build.ps1`、已有测试均无差异，暂存区为空。任务/spec/历史报告/流水/索引行尾检查通过，任务引用存在，日志被Git忽略。

## 结论

补充修复及中间UI/XAML编译完成，未提交；规范与历史任务已同步，主人关于“仍无法滚动”的反馈已纳入权威UI规范。最新候选为 `src/Starward/bin/x64/Debug/net10.0-windows10.0.26100.0/win-x64/Starward.exe`，未启动、替换旧测试副本或变更真实数据。后续需按授权在默认窗口/144 DPI复核普通鼠标双向滚轮、原生横向手势、滚动条、卡片区服点击及统计区滚动。本轮未运行任何测试及完整打包；编译和静态证据仅覆盖实现，运行时交互保持待验。
