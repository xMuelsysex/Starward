# 鹰角卡片艺术字尺寸对齐与终末地 Logo

## 目标与决策

- 主人要求明日方舟艺术字大小与其他游戏一致，并补上终末地艺术字。
- 当前明日方舟艺术字在768×432画布中占宽576px（75%），仅按画布适配卡片；需要对照HoYoPlay实际Logo可见轮廓，统一卡片上的视觉占比。字号在本场景为图片轮廓的显示尺寸。
- 最小实施方向：根据公开HoYoPlay卡片Logo素材确定尺寸参照，调整明日方舟本地PNG的透明留白，并获取终末地官方透明Logo，接入同一`GameBizDisplay.LogoUrl`映射。保持公共XAML、悬停动画、GameBiz渠道、其他素材与业务能力原样。
- 工作区目标源码差异均为前序本会话已知修改，未发现新增冲突，保持已有滚动、视频与资料迁移改动。只使用原生PowerShell；不提交、测试、启动应用或完整打包。
- 源素材、抓取响应和编译日志留在忽略的local-data/artwork；入库PNG及来源记录与实际候选对应。现有契约文字标题断言与新需求冲突，本轮保持未改未运行。

## 计划

1. 确认米家Logo显示占比、终末地第一方素材来源（完成）。
2. 制作统一尺寸的两款透明Logo，接入终末地（完成）。
3. 离线中间UI/XAML编译完成，最终静态diff检查结果见下。
4. 更新素材来源、既有spec、前序任务与流水（完成）。

## 验证记录

- 已读取选择器模板：卡片192×108 DIP，Logo共用CachedImage与同一动画，无单独FontSize。
- 当前图标、普通文字可见性及HoYoPlay优先级已有实现，复用最终Logo来源决定文字显示。
- 2026-10-29读取公开HoYoPlay getGames中的三款官方Logo，测量alpha≥16轮廓；同一192×108 DIP卡片上，原神58.62×45.69、星铁84.92×46.15、绝区零102.92×36.92 DIP。参考响应及图片均留在忽略目录，未加到应用。
- 两款鹰角Logo统一为416×234透明画布，按208×100px包围盒等比居中，明日方舟约96×45.22 DIP，终末地约42.30×46.15 DIP；保持官方轮廓、白色字形和完整透明留白。主会话已读取两张最终PNG核对内容，界面效果待验。
- 终末地来源为官网HTML的Header_logo链接内SVG，214×233、一个path，采用evenodd填充；已排除带光晕的装饰PNG。素材依据、尺寸参照及转换参数由 `asset-source.md` 负责。
- 临时分析命令一次JavaScript引号错误未执行；一个开发期脚本使用PowerShell只读变量HOME失败，已改为homeIndex，现有已保存HTML/CSS继续只读提取。未变更系统策略或应用环境。公开HoYoPlay响应首次PowerShell字符解码有中文乱码，本轮只消费未受影响的biz/URL字段，记录该限制。
- 中间UI/XAML编译于2026-10-29 00:16:51 +08:00完成，exit 0，0 error/70 warning（CS0162×2、IL2026×65、IL2087×3）。两张PNG均复制至Debug输出，明日方舟6,304字节、终末地4,986字节。命令：

  ```powershell
  & 'C:/Program Files/dotnet/dotnet.exe' `
    'C:/Program Files/dotnet/sdk/10.0.301/MSBuild.dll' `
    'src/Starward/Starward.csproj' -restore -t:Build -p:Platform=x64 `
    '-p:RestoreSources=C:/Users/Muelsyse/.nuget/packages' `
    '-p:CsWinRTWindowsMetadata=C:/Users/Muelsyse/.nuget/packages/microsoft.windows.sdk.net.ref/10.0.26100.57/winmd' `
    -verbosity:minimal
  ```

- 明确退出码与日志位于 `local-data/artwork/2026-10-29-hypergryph-logos/ui-build-result.json` 和 `ui-build.log`。`git diff --check` exit 0（已有.gitignore的LF→CRLF提示）；源码仍为此前3处修复加本轮GameBizDisplay，新增源码资源精确为两张Logo。SDK/构建脚本/既有测试无diff、暂存区为空；本轮任务/来源/spec/前序任务/流水/索引行尾与引用检查通过，证据日志被Git忽略。所有测试与桌面复测保持未执行。

## 结论

明日方舟尺寸对齐和终末地艺术字接入完成，仅修改 `GameBizDisplay.cs` 与两款Logo资源，复用公共XAML；官服/B服按GameBiz家族共用，HoYoPlay远程Logo优先级和现有文字可见性保持。源码/素材编译与资源复制已确认，规范和前序任务已同步；未运行测试、应用、完整打包或提交，真实数据保持原样。界面实际观感、旧契约断言同步及公开素材再分发许可保持待验/待确认。
