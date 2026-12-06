# Implementation Plan: 鹰角官服游戏设置

## Checklist

1. 定位现有设置读写入口
   - `src/Starward/Features/GameSetting/GameSettingService.cs`
   - `src/Starward/Features/GameSetting/GameSettingPage.xaml.cs`
   - `src/Starward.Core/GameBiz.cs` / `GameRegistry.cs`
2. 增加鹰角官服注册表路径常量或服务内映射。
3. 扩展 `IsResolutionSettingSupported`，只启用 `arknights_cn` / `endfield_cn`。
4. 扩展 `GetGameResolutionSetting`：
   - 读取 Unity Screenmanager 宽高和全屏。
   - 宽高无效时 fallback 到 `common_setting.resolutionSetting`。
5. 扩展 `SetGameResolutionSetting`：
   - 写 Unity Screenmanager 宽高、全屏、UseNative。
   - 更新 `common_setting_h2012961537.resolutionSetting`，保留未知字段。
6. 更新 `GameSettingPage` 分辨率启用条件，纳入官服鹰角游戏。
7. 搜索确认 B 服没有被启用。
8. 运行验证：
   - 快速编译：`dotnet build src/Starward.sln -v minimal` 或项目可用的最小编译命令。
   - 如编译成本过高，至少运行 `dotnet build src/Starward/Starward.csproj -v minimal`。
   - 可用时运行 `dotnet run --project src/Starward.ContractTests/Starward.ContractTests.csproj`。

## Review Gates

- Diff 只触及任务文档和相关设置代码。
- 没有读取/写入账号、登录缓存、SDK cache。
- 现有米哈游设置逻辑保持原样。
- 异常不被静默吞掉；页面已有错误显示路径可工作。

## Rollback

- 回退 `GameSettingService` 和 `GameSettingPage` 中新增的鹰角分支即可禁用功能。
- 未涉及数据库或迁移，无持久 schema 回滚。
