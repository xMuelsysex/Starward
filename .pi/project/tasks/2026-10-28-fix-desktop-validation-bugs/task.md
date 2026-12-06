# 修复桌面验证发现的两项缺陷

## 目标与决策

- 主人于2026-10-28授权修复上一轮Orca桌面测试确认的BUG-01、BUG-02；基线为 `ef3020f`。
- BUG-01：`GameSelector.xaml` 中游戏卡片横排，外层 `ScrollViewer` 采用默认禁用的横向滚动，1800×1014物理像素/144 DPI下鹰角卡片被裁切。
- BUG-02：`GryphlineOfficialVideoContent.Video` 把未使用的 `content.video` 声明为字符串，实际国服响应该字段为对象，导致整个列表反序列化失败。背景服务实际消费 `Cover.Url`、`Preview.Url`；全局搜索未见该属性消费者，现有Global样例字符串同样未消费。
- 实施为根因最小修复：显式启用选择器外层横向滚动和自动滚动条；删除未使用的 `video` DTO映射，保持预览视频播放规则、网络请求和错误日志路径原样。采用精简消费字段的模型，避免新增双形态转换器。
- 源码范围仅 `src/Starward/Features/GameSelector/GameSelector.xaml` 与 `src/Starward.Core/Hypergryph/HypergryphLauncherContent.cs`。入口检查无源码或暂存冲突，已有资料迁移等工作区变更保留；无分支/提交/发布操作。
- 本轮执行中间编译和静态检查；不新增或运行测试，不操作桌面程序，不联网抓取接口。行为复测与完整打包保持未验。

## 计划

1. 读取现有规范、历史测试证据、实现与调用点，检索相关现有测试及消费者（完成）。
2. 实施两处局部改动（完成）。
3. 使用已记录的SDK10.0.301/本地Windows元数据进行离线中间UI编译，检查diff与范围（完成；收尾静态结果见下）。
4. 定点更新既有权威spec，关联历史缺陷与本任务，记录检查结果和流水（完成）。

## 验证记录

- 静态证据：`GameSelector.xaml` 外层 `ScrollViewer` 缺少横滚配置；顶部图标栏已有独立横滚配置。`BackgroundService.CreateGryphlineOfficialVideoBackgrounds` 只消费Cover/Preview，不消费Content.Video。
- 现有 `GryphlineOfficialVideoJsonHandler` 样例中的video为嵌入URL字符串，背景断言读取preview URL；本轮只读其内容，保持测试源码原样。
- 中间编译使用原生PowerShell，exit 0，Core/Language/RPC/UI均生成程序集；日志中0条error、72条warning（CS8600×2、CS0162×2、IL2026×65、IL2087×3）。日志：忽略目录 `local-data/desktop-validation/2026-10-28/fix-compile/ui-build.log`。

  ```powershell
  & 'C:/Program Files/dotnet/dotnet.exe' `
    'C:/Program Files/dotnet/sdk/10.0.301/MSBuild.dll' `
    'src/Starward/Starward.csproj' -restore -t:Build -p:Platform=x64 `
    '-p:RestoreSources=C:/Users/Muelsyse/.nuget/packages' `
    '-p:CsWinRTWindowsMetadata=C:/Users/Muelsyse/.nuget/packages/microsoft.windows.sdk.net.ref/10.0.26100.57/winmd' `
    -verbosity:minimal
  ```

- 差异自查：选择器仅增加两个XAML属性；DTO仅移除无消费者的Video映射，背景转换、源生成注册、已有测试、请求及异常处理保持原样。卡片宽度/间距实际为192/16 DIP，历史报告200/6 DIP的描述已校正，8卡宽度估算1648 DIP保持一致。
- `git diff --check` exit 0（已有 `.gitignore` LF→CRLF提示）；源码diff精确为2文件、2行新增/4行删除。`global.json`、`build.ps1`、`src/Starward.ContractTests` 均无差异，暂存区为空；任务/spec/流水/索引行尾检查通过。`git check-ignore` 确认编译日志被忽略，规范及报告的任务引用已回读核对。

## 结论

当轮两项源码改动及中间UI/XAML编译完成，未提交；当时的修复后行为仍未验。随后主人反馈游戏列表仍无法滚动，横向布局与鼠标交互已转入 [补充修复任务](../2026-10-28-game-card-horizontal-scroll/task.md)，该用户反馈修正了此前将开启外层横滚视为完整解决方案的判断。视频模型改动保留，真实HTTP反序列化与播放效果待验。权威规范为既有 `frontend/quality.md` 与 `backend/hypergryph-launcher-content.md`；完整打包及所有测试均未执行。
