# Starward 自动化回归

仓库根目录使用 Windows PowerShell 7、Git、`global.json` 对应 SDK。提前准备两个测试项目引用的 NuGet 包；运行器只指定本地空源，从已有缓存还原。使用控制台运行器而非 `dotnet test`。打包还需要完整发布依赖、Windows SDK、Visual Studio MSBuild 和 C++ 工具链。

```powershell
./test.ps1 -Suite Quick
./test.ps1 -Suite Integration
./test.ps1 -Feature Mods
./test.ps1 -Suite Full -DotNet "$env:LOCALAPPDATA/Microsoft/dotnet/dotnet.exe"
```

| Suite | 内容与边界 |
| --- | --- |
| Quick（默认）或 Unit | Core、正式渠道模型、游戏身份和配置；进程内配置和占位文案替代 WinUI。 |
| Integration | 链接正式服务，在本轮目录新建 SQLite、重放 v18 迁移、检查多目录和五款游戏的 Mod 文件操作。HTTP 使用内存响应，不访问真实服务，不执行游戏或加载器。 |
| Stability | 五款游戏分别循环禁用和启用临时 Mod，并检查每轮状态。 |
| Performance | 单独运行。按 `test.config.json` 的规模和次数扫描空 Mod 目录。查看 `cases.json` 的 DurationMs；仅校验数量，不设耗时门槛。 |
| Package | 通过 `build.ps1` 新建 x64 发布目录，核对构建前后输入、运行文件排除、ZIP 解包大小、关键文件、版本和三份参数。测试版本不是发布版本。 |
| Smoke / UI | 先打包，再启动解包后的版本目录客户端。Smoke 检查启动、设置和退出；UI 另做渠道全关、重启恢复鹰角和中英文切换。不覆盖原生根启动器运行或真实游戏操作。 |
| Full | Quick + Integration + Stability + Package + UI。缺少桌面条件时仍执行前四层，结果为 BLOCKED。 |

`-Feature GameSelector` 只筛选快速用例；`Mods`、`Hypergryph` 还筛选集成用例。不要与其他套件组合。`.github/workflows/regression.yml` 在 main 推送或 PR 时准备依赖并运行 Quick、Integration，手动触发可选 Package。CI 不运行桌面，不上传候选、数据库或截图。

## 桌面隔离

在空闲、已解锁的 Windows 交互桌面运行 `./test.ps1 -Suite UI -IsolatedDesktop`。`Smoke` 和 `Full` 也需要该开关；已有 Starward 进程时跳过桌面并报告 BLOCKED。脚本会激活窗口，只对匹配候选路径、PID 和测试标题的窗口操作。

运行器只给解包后的版本目录客户端传入单一参数 `--desktop-test`。每次解包新建 `app-<版本>/DesktopTest/`，同轮重启复用其中的 `UserData/`、`config.ini`、`cache/` 和 `log/`，进程内 WebView2 数据目录指向 `webview/`。测试实例使用 `Starward.DesktopTest`，跳过托盘、热键、手柄、退出备份、自动更新、日志上传和渠道资源预取。默认 HTTP 客户端和文件缓存拒绝网络请求。

这是应用级回归隔离，不创建系统沙箱，不保证任意页面断网。勿在测试实例中登录、安装游戏或操作系统设置。失败时检查 `summary.json` 的 `remainingClient` 和 `profile`；脚本不强杀进程。控件树和窗口区域截图可能含其他窗口内容，限本地使用。

## 证据

每次新建 `local-data/test-runs/<时间戳>-<PID>/`，保留 `summary.json`、`cases.json`、`report.html`、`results.trx` 及运行日志。断言失败 FAIL、运行异常 ERROR、条件不足 BLOCKED 都使脚本失败。TRX 将 BLOCKED 标为 NotExecuted。摘要记录 HEAD、工作区路径、SDK 和时间；打包另存 `build-input.txt`、`manifest.txt` 和候选，桌面记录 PID、路径和启动时间。只凭 HEAD 不能还原脏工作区。各层独立判定，脚本加载和构建成功都不能证明 UI 可用。
