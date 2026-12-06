# 鹰角游戏区服头像

## 目标与决策

- 主人明确要求明日方舟、终末地的中国服将CN文字头像替换为森空岛，哔哩哔哩服替换为B站图标。
- 根因：`GameBizIcon` 对所有已知鹰角GameBiz返回透明ServerIcon并覆盖CN/GL/B文字徽标。共享绑定已经覆盖区服菜单、当前游戏角标、固定图标、安装统计与启动设置。
- 最小实施：新增官网第一方森空岛PNG；鹰角cn使用森空岛，bilibili复用现有 `gameicon_bilibili.png`，隐藏这两类文字覆盖层。隐藏的global继续使用原GL徽标，米家区服映射和游戏图标保持原样。
- 仅修改 `GameBizIcon.cs` 和新增森空岛资源；保留此前艺术字/滚动/视频修复及资料整理。目标源码无既有差异，无工作区冲突，不新建分支、不提交。
- 本轮执行原生PowerShell离线中间编译和静态检查；不新增/修改/运行测试，不启动应用、不完整打包、不触碰账号或真实数据。历史契约断言仍要求鹰角透明ServerIcon/CN/B文字，按本轮测试边界保持未改未运行，后续需同步。

## 计划

1. 核对绑定和资源，获取森空岛官网标识并记录来源（完成）。
2. 更新共享ServerIcon和文字徽标映射（完成）。
3. 中间UI/XAML编译及输出资源检查完成，最终静态检查见下。
4. 同步现有UI规范及流水（完成）。

## 验证记录

- 2026-10-29森空岛公开首页返回HTTP 200，apple-touch-icon和shortcut icon均指向 `https://bbs.hycdn.cn/public/skland-web/image/11a014c95c5ee68fe26c17995aa44a64.png`。
- B站图标来自现有Starward.Assets资源，已出现在Debug的Assets/Image目录；本轮直接复用应用既有URI，无新增B站图片副本。
- `GameSelector.xaml` 4个槽位和 `GameLauncherSettingDialog.xaml` 共用ServerIcon与文字可见性，无需改XAML。
- 森空岛官网原始PNG为64×64、BGRA32、6,324字节；主会话已读取确认图案。新增 `gameicon_skland.png`，B站沿用1,418字节的现有PNG。
- 2026-10-29 00:34:06 +08:00，中间Debug x64 UI/XAML编译exit 0，0 error/70 warning（CS0162×2、IL2026×65、IL2087×3）；两种区服头像均存在于输出目录。

  ```powershell
  & 'C:/Program Files/dotnet/dotnet.exe' `
    'C:/Program Files/dotnet/sdk/10.0.301/MSBuild.dll' `
    'src/Starward/Starward.csproj' -restore -t:Build -p:Platform=x64 `
    '-p:RestoreSources=C:/Users/Muelsyse/.nuget/packages' `
    '-p:CsWinRTWindowsMetadata=C:/Users/Muelsyse/.nuget/packages/microsoft.windows.sdk.net.ref/10.0.26100.57/winmd' `
    -verbosity:minimal
  ```

- 日志与明确退出码保存于忽略目录 `local-data/artwork/2026-10-29-hypergryph-channel-icons/ui-build.log` 和 `ui-build-result.json`；`git diff --check` exit 0（已有.gitignore的LF→CRLF提示）。本轮GameBizIcon差异7行新增/14行删除并新增1张PNG，其余源码差异为先前修复；SDK/构建脚本/既有测试无diff、暂存区为空。任务/spec/来源/方案/流水/索引行尾与引用检查通过，证据日志被Git忽略。

## 结论

共享头像映射与中间编译完成，两款国服显示森空岛、B服显示B站并隐藏文字覆盖层；隐藏的Global和米家显示语义保持。现有绑定同步区服菜单、当前角标、固定栏、统计及启动设置，区服名称、GameBiz身份及启动/安装能力保持原样。未测试、启动应用、完整打包或提交；运行时外观、旧契约断言同步与公开素材再分发许可保持各自待验/待确认状态。
