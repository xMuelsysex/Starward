# 森空岛前端与 Starward 视觉统一

## 目标与决策

- 主人要求“重新设计一下项目森空岛里面的前端，要求和现有的starward保持一致性”。范围覆盖明日方舟/终末地官服与B服的共享森空岛页面。
- 现状：终末地使用手工模块按钮、固定工业配色、方括号/条码装饰、深色丰碑及浅色角色名牌；方舟有独立固定高亮样式。大尺寸固定列及嵌套滚动降低一致性和窄窗可用性。
- 对齐基线：GameRecordPage原生NavigationView、GachaLogPage的44 DIP标题行/20字重/24外距、既有主题Brush和原生按钮/ProgressBar/筛选控件。页面局部使用统一卡片、层级字体、8/12/16/24间距，移除独立工业配色与装饰。
- 终末地保留8模块本地切换，用原生可收起侧栏显示选中态；方舟保留纵向概览/统计/角色。统一资料概览、角色卡/筛选与登录/空态，页级状态文字和操作在任意模块可见。
- 保留GameBiz能力边界、扫码弹窗/取消、渠道选择、临时凭据、刷新、UID脱敏、筛选/排序/角色详情及Service数据来源；Core/认证/数据持久化保持原样。仅页面XAML、代码后置及必要的现有显示属性访问性调整。
- 工作区先前资料迁移、选择器、品牌/渠道图标、视频DTO改动保持原样；Skland目标文件进入本轮前无diff，无冲突。无分支/提交/部署操作。
- 按当前授权只执行离线中间UI/XAML编译与静态检查；不新增或运行测试、不启动程序、不访问真实账号或数据、不执行完整打包。

## 计划

1. 主会话完整读取页面、代码后置及现行森空岛/WinUI规范；探子并行核对Starward样式和业务不变量（完成）。
2. 重做XAML布局及最少的导航/显示绑定，移除已无消费者的视觉状态（完成）。
3. 执行原生PowerShell离线Debug x64中间编译、diff范围和资源引用检查（完成；最终记录检查见下）。
4. 更新现行森空岛UI合约和流水，保留历史设计与未验边界（完成）。

## 验证记录

- 已读取全部1422行XAML、866行代码后置，参考GameRecordPage、GachaLogPage、TravelersDiaryPage与TrailblazeCalendarPage真实用法。
- 现有ContractTests仅静态阅读，不修改/运行；其中旧标题/样式断言可能与新展示要求有差异，交付时说明。
- 首次编译失败：XAML实例函数绑定遇到静态 `LoginActionText`，改为实例方法后解决。第二次失败为标准bin的apphost复制被正在运行的进程占用（MSB3027/MSB3021）；保持运行窗口原样，显式OutDir到忽略目录完成编译。
- 最终离线Debug x64 UI/XAML中间编译于2026-10-29 02:05:19 +08:00返回exit 0，0 error、70 warning（CS0162×2、IL2026×65、IL2087×3）。实际命令：

  ```powershell
  & 'C:/Program Files/dotnet/dotnet.exe' `
    'C:/Program Files/dotnet/sdk/10.0.301/MSBuild.dll' `
    'src/Starward/Starward.csproj' -restore -t:Build -p:Platform=x64 `
    '-p:RestoreSources=C:/Users/Muelsyse/.nuget/packages' `
    '-p:CsWinRTWindowsMetadata=C:/Users/Muelsyse/.nuget/packages/microsoft.windows.sdk.net.ref/10.0.26100.57/winmd' `
    '-p:OutDir=D:/github/Starward/local-data/desktop-validation/2026-10-29/skland-starward-ui/app/' `
    -verbosity:minimal
  ```

- 日志与明确退出码：`local-data/desktop-validation/2026-10-29/skland-starward-ui/final-ui-build.log`、`final-ui-build-result.json`；`git check-ignore`确认被忽略。独立输出中的exe、dll和森空岛图片均存在；本轮未启动该候选。
- 独立只读复核发现新版统计与模块中有展示遗漏，主会话抽查后保留账号收藏、地区资金上限，探索项使用Service已有的count/total Detail，移除额外推导的奖章展示数量；概览文本可换行，进度更新先设置Maximum再设置Value。最终Service/ Core/认证实现均无本轮差异。
- 影拓丰碑使用ComboBox和选中属性直接刷新，移除旧类别按钮命令/事件及无消费者的模块命令。角色详情保留原始DetailText；取消/失败、刷新、UID脱敏及卸载清理保持原逻辑。
- XAML XML解析通过；页面未留下旧工业样式键、固定十六进制配色或已删除视觉状态引用。现有ContractTests静态读取，工业样式、标题文本/RelayCommand断言与新展示要求存在待同步项，未编辑或运行。
- 最终 `git diff --check` exit 0（已有 `.gitignore` 和两处页面文件LF→CRLF提示）；本轮业务源码精确为页面XAML及代码后置，合计445行新增/1396行删除。Service/Core/SDK/构建脚本/测试均无diff，暂存区为空。任务/spec/历史设计/知识入口/流水/索引行尾检查通过，抽查6处新引用均可解析，XAML XML解析通过；编译证据保持Git忽略。

## 结论

森空岛Starward风格改版与独立目录中间编译完成，业务源码仅修改SklandPage.xaml和SklandPage.xaml.cs；数据投影、Core/认证、数据库和先前工作区修改保持原样。现行UI规范、森空岛边界合约、知识入口及历史设计后续状态已同步，未提交。

最新候选：`D:/github/Starward/local-data/desktop-validation/2026-10-29/skland-starward-ui/app/Starward.exe`。运行中的标准bin旧程序未关闭；直接再次启动时可能触发单实例激活，查看改版需主人先关闭旧窗口。候选未配置独立便携数据库，启动的数据选择沿用现有AppConfig流程；本轮未启动或修改任何运行数据。

桌面宽窄窗口、主题、真实登录/刷新、全部模块和角色筛选点击的表现保持待验；未运行任何测试或完整打包。旧ContractTests的展示断言仍待单独授权后同步。编译通过仅证明本地候选生成，运行时界面保持待验。
