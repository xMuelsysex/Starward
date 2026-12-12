# Starward 离线回归

在仓库根目录使用 PowerShell 7，准备 `global.json` 对应 SDK、Git 和本机 NuGet 缓存中的 `CommunityToolkit.Mvvm` 8.4.2。脚本只指定本地还原源，不安装 SDK 或改写系统源。

```powershell
./test.ps1 -Suite Quick
# PATH 中只有旧 SDK 时，显式指定用户安装的 SDK
./test.ps1 -Suite Quick -DotNet "$env:LOCALAPPDATA/Microsoft/dotnet/dotnet.exe"
```

当前只有 Quick，使用控制台运行器，不经 `dotnet test`。直接引用 Core，链接正式 `LauncherConfigModel.cs`，以进程内配置和占位文案替代 WinUI 宿主。修改受支持的游戏或区服时，先核实业务契约，再更新 `Starward.UnitTests/Cases.cs` 的预期值。

每次执行保留 `local-data/test-runs/<时间戳>-<PID>/`，不覆盖历史、不提交原始文件。`summary.json` 记录基线提交、工作区路径、SDK、时间和结果；`run.log` 保存编译及运行输出；运行器完成后生成 `cases.json`，含每项状态和失败详情。断言失败为 FAIL，环境异常为 ERROR，均以脚本失败结束。运行器启动前失败可能只有摘要。未提交输入只记录路径，不能凭 HEAD 还原差异。

## 首批基线（2026-12-13）

`b4ea306d` 加本次测试文件，SDK 11.0.100，51/51 通过：渠道选择和编辑勾选 12、HoYo 身份 15、未知身份 3、鹰角能力 6、目录和别名 10、Mod 参数 5。未验证客户端重启后设置持久化、UI 语言刷新、真实接口或游戏运行。

后续按阶段扩展：隔离 SQLite、临时文件和模拟 HTTP；独立 Windows 桌面候选的 UI 回归；正式 `build.ps1` 包验证与汇总报告；性能基线和 CI。离线源具备测试依赖后再接入 xUnit v3 和 TRX。各阶段单独记录证据，Quick 不能代替桌面或打包验收。
