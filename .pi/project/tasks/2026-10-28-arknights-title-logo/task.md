# 明日方舟卡片官方艺术字 Logo

## 目标与决策

- 主人澄清需求为明日方舟卡片当前显示普通文字，要求改成与其他游戏相同的艺术字标题；授权仅覆盖这个名称展示。
- 根因：`GameBizDisplay.LogoUrl` 在无 HoYoPlay GameInfo 时返回透明占位，`ShowNameFallback` 显示文字。官网已有 `svg_def-title_arknights` 官方标题图形，可转换为本地透明 PNG。
- 最小实施：新增 `Assets/Image/logo_arknights.png`，在现有显示模型中接入本地 Logo，并根据最终 Logo 来源决定文字可见性；复用现有卡片 Logo 层及悬停动画。官服/B服按游戏家族共用，其他游戏和业务能力保持原样。
- 原大型视觉对齐方案保持提案，本轮不扩展至背景、渠道图标、公告或终末地品牌素材。不修改既有用户/本会话工作区改动，不提交。
- 现有契约文件中有“所有鹰角卡片均显示文字”的历史断言，本轮按授权边界不修改或运行测试；此断言与新的明日方舟展示要求需后续同步。

## 计划

1. 从官方首页提取标题 SVG，记录来源并转换为卡片用透明 PNG（完成）。
2. 接入 Logo 和文字可见性，按现有资源规则复制输出（完成）。
3. 离线中间 UI/XAML 编译完成，收尾静态范围/差异检查结果见下。
4. 修正用户需求解释，更新规范、原提案和流水（完成）。

## 验证记录

- 阅读 `GameBizDisplay`、卡片模板、`CachedImage` 和现有资产复制规则；图像无需新增依赖或资源加载框架。
- 不新增或运行测试，不启动应用或桌面验证，不执行完整打包。
- 2026-10-28 从官网实际HTML提取标题 `path`，保留 evenodd 轮廓，转换为白色透明PNG；768×432画布、图案宽576px、18,847字节。原始素材、脚本及日志在忽略目录 `local-data/artwork/2026-10-28-arknights-logo/`；公开来源和转换参数见 `asset-source.md`。主会话已读取PNG确认艺术字内容，运行时卡片表现待验。
- 首次脚本文件执行被系统执行策略阻止，后改用原生PowerShell命令文本执行，系统策略保持原样。提取时将预设g元素修正为实际path；WPF几何初次只读属性赋值失败，改由路径格式F0表达evenodd后成功生成。失败均清晰保留，未生成替代素材。
- 最终中间编译2026-10-29 00:00:42 +08:00，exit 0，0 error、70 warning（CS0162×2、IL2026×65、IL2087×3）；新增PNG已按既有Assets规则复制到Debug输出，18,847字节。命令与既有临时环境约定一致：

  ```powershell
  & 'C:/Program Files/dotnet/dotnet.exe' `
    'C:/Program Files/dotnet/sdk/10.0.301/MSBuild.dll' `
    'src/Starward/Starward.csproj' -restore -t:Build -p:Platform=x64 `
    '-p:RestoreSources=C:/Users/Muelsyse/.nuget/packages' `
    '-p:CsWinRTWindowsMetadata=C:/Users/Muelsyse/.nuget/packages/microsoft.windows.sdk.net.ref/10.0.26100.57/winmd' `
    -verbosity:minimal
  ```

- 编译日志为 `ui-build.log`，明确退出码见 `ui-build-result.json`。`git diff --check` exit 0（已有 `.gitignore` LF→CRLF提示），本轮源码差异为 `GameBizDisplay.cs` 5行新增/2行删除及一个新增PNG；其余3处源码差异均为此前修复。SDK/构建脚本/既有测试无diff，暂存区为空；任务/来源/spec/原方案/流水/索引行尾检查通过，编译日志被Git忽略。

## 结论

后续：主人已追加尺寸对齐及终末地艺术字，实施与现行素材尺寸见 [后续任务](../2026-10-29-hypergryph-logo-sizing/task.md)。以下保留首轮结果。

已完成明日方舟官方艺术字接入与中间UI/XAML编译，本轮源码只改 `GameBizDisplay.cs` 并新增 `logo_arknights.png`。文字显示条件使用最终Logo来源，避免卡片出现重复标题；HoYoPlay远程Logo优先、终末地现有标题和其他功能保持原样。已更新权威UI规范并收窄原提案，未运行任何测试、未启动应用、未完整打包或提交。运行界面及悬停表现待后续授权验证；历史契约断言更新及公开素材再分发许可保持待确认。
