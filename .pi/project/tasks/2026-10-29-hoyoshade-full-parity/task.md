# HoYoShade-Hub 全功能逐步接入

## 目标与决策

- 主人要求按次序接入HoYoShade-Hub尚缺功能，最终达到其功能范围。基线为上游 `92fd08aa006e3da87526059f5bde162f08969d9e` 与本项目原生Shade模块；保留Starward品牌、鹰角和账号数据体系。运行时源码/协议参考 `379a30319e7a7f8480b20d013d4ca30b23ce021b`。
- 主人已明确选择“部署环境允许联网”，权威约定更新至 [环境规范](../../spec/backend/environment.md#hoyoshade-deployment-connectivity)。在线版本/包清单、下载/更新及应用级网络能力可以实现；本轮仅编写代码与编译，不下载或执行运行时、不安装/注入，不变更游戏文件、系统时间/权限/网络策略。
- 实施顺序：初始化及双框架组件/状态/维护 → 预设策略、截图集成及启动模式 → 摄影插件 → 诊断/修复工具 → 联网更新与网络设置统一收尾。实现结果按 [13组功能核对表](./parity.md) 记录，源码接入/编译与运行验证分别表述。
- 数据沿用UserDataFolder/Shade，GameBiz为档案身份。清单扩展为schema 2，schema 1保留原HoYoShade含义及既有引用；组件修改发布新版本，用户预设独立，避免平行配置体系。端点、协议和重要参数统一在根 `shade.config.json`。
- Starward原有普通启动、全局唤起、截图/背景等能力复用；第一页欢迎/安装向导采用原生卡片及六Pivot管理页。原生页面遵循Starward主题，详细布局与业务边界由 [UI规范](../../spec/frontend/css-design.md#hoyoshade-management-page) 和 [集成合约](../../spec/backend/hoyoshade-integration.md) 负责。
- SDK锁定、真实数据、先前森空岛/选择器/品牌素材与其他工作区修改保持原样。无新增工作区冲突，未创建分支、提交、tag或部署；不新增或运行任何测试，完整打包保持未执行。

## 计划

1. 提取上游安装/效果包/插件/工具契约，确定依赖及参数，更新联网约定（完成）。
2. 接入初始化、双框架、版本/效果包管理与维护（源码接入及编译完成）。
3. 接入预设更新策略、截图自动收集、独立注入及组合启动（源码接入及编译完成）。
4. 接入摄影插件、诊断、修复、校时与应用网络设置（源码接入及编译完成）。
5. 独立目录离线Debug UI/XAML编译、静态复核及差异清单、规范和流水（完成；最终范围/记录检查见验证记录）。

## 验证记录

- 原生PowerShell核对2026-10-29工作区：main领先本地origin/main四个提交；未刷新远端。既有工作区修改保持原样。
- 主会话读取现行README、环境/集成规范、上一任务与Shade实现；探子仅做静态定位/核验，主会话抽查并承担全部源码修改和最终检查。没有运行外部功能或测试。
- 本轮扩展 `Features/Shade/` 的Models/Service/Launch/Page，增加Install/Network/Tool服务；接入DI、主窗口更新提示、启动页/服务、ScreenshotPage和根参数。游戏包/账号/森空岛数据服务及真实数据库保持原样。
- 静态闭环修正包括：框架资产精确匹配；更新提示接MainView.Loaded；双框架安装接页面；本地解压/复制和发布前取消；组件旧文件归属；预设更新策略；ReShade安装包仅提取DLL；启动结果类型化；插件/外部启动等待实际游戏并登记PID；会话预设并行编辑冲突保留；截图新目录消息及完整路径去重；校时独立停止及离页取消；ECH HEAD/Range校验与实时进度。
- 独立复核意见按当前源码判断：READY只读stderr符合已取证的上游协议；仅摄影插件由插件自管，无着色器会话；双框架循环内刷新可保留前一成功目标，后续迭代仍会更新主版本ID。ECH续传应校验GET最终响应的范围；HEAD不承担GET Range语义。HTTP下载使用ResponseHeadersRead，后续流读取与SendAsync的超时边界分别处理。探子的这些意见未当作已复现故障。
- 初次构建失败保留在 `initial-build.log`：UdpClient取消重载不适用及ProbeSourcesAsync缺失；改用Socket连接并补方法。第二次失败在 `second-build.log`：MVVM消息扩展命名空间缺失；补齐后 `third-build-result.json` 于15:42:27返回exit 0。
- 后续增加目标检测时引入ThreadState命名歧义（`final-build.log`，19:29 exit 1）；限定CancellationTokenSource别名后 `final-build-2` 返回exit 0。最终调整ECH长下载为连接超时、HEAD输出NUL后重新编译。
- **最终候选编译：2026-10-29 19:43:15 +08:00，exit 0，0条error、70条warning**（CS0162×2、IL2026×65、IL2087×3）。原生PowerShell执行：

  ```powershell
  & 'C:/Program Files/dotnet/dotnet.exe' `
    'C:/Program Files/dotnet/sdk/10.0.301/MSBuild.dll' `
    'src/Starward/Starward.csproj' -restore -t:Build -p:Platform=x64 `
    '-p:RestoreSources=C:/Users/Muelsyse/.nuget/packages' `
    '-p:CsWinRTWindowsMetadata=C:/Users/Muelsyse/.nuget/packages/microsoft.windows.sdk.net.ref/10.0.26100.57/winmd' `
    '-p:OutDir=D:/github/Starward/local-data/desktop-validation/2026-10-29/hoyoshade-full-parity/app/' `
    -verbosity:minimal
  ```

- 证据位于Git忽略目录 `local-data/desktop-validation/2026-10-29/hoyoshade-full-parity/`：`final-build-3.log`、`final-build-3-result.json`。exe/dll、参数、MIT声明及页面绑定/XBF等编译输出存在；本轮未启动该候选。
- 当前旧ContractTests包含源码字符串契约，与新模式/启动实现的断言需后续单独同步；文件保持原样，旧两参数可调用启动API保留。编译成功不替代运行验证。
- 收尾 `git diff --check` exit 0（已有.gitignore及森空岛页面LF→CRLF提示）；root JSON、ShadePage XAML和csproj XML解析通过。9份规范/任务/使用说明/流水行尾检查及7处引用存在性检查通过，源码范围为既有/本轮合计15个已跟踪路径及已列出的新增Shade/素材文件；SDK锁定、build.ps1、ContractTests保持无diff，暂存区为空。
- 初次候选文件检查误用通用名称 `resources.pri` 而失败；实际项目生成 `Starward.pri`。按真实文件名重新核对exe/dll/PRI/参数/MIT声明、参数内容一致性及程序集晚于Shade源码的时间关系均通过；编译证据经 `git check-ignore` 确认为忽略。此检查未启动候选。

## 结论

已盘点的13组HoYoShade-Hub特色功能完成原生源码接入及Debug x64 UI/XAML中间编译；其行为、适配差异及未验条件见 [核对表](./parity.md)。使用入口与操作顺序见 [docs/HoYoShade.md](../../../../docs/HoYoShade.md)，现行集成合约和相关索引已同步。未提交。

候选：`D:/github/Starward/local-data/desktop-validation/2026-10-29/hoyoshade-full-parity/app/Starward.exe`。独立输出目录沿用应用既有数据选择流程；当前旧程序保持原样，查看新版需主人关闭旧版以避免单实例激活。

实际导入/下载/恢复/注入、游戏或插件启动、校时/删除/网络选项使用、桌面主题/缩放布局、运行时权限/游戏版本兼容性均保持待验；未执行测试、完整打包、其他架构构建或发布。第三方内容适用各自许可，预置源/服务可用性未联网验证。

自动恢复范围仍限ReShade.ini；上游可能影响的其他游戏文件和权限需独立备份。旧版本、运行副本、失败暂存和恢复前目录保留并可能占用空间；预设观察回写需要应用保持运行，独立注入目标已退出时仅保留会话及日志。
