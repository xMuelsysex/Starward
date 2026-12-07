# WinUI UI Quality Guidelines

> Starward frontend quality means maintainable WinUI 3/XAML/C# UI that follows existing page, control, and MVVM patterns.

## Before Finishing UI Work

For documentation-only changes, validate Trellis context files. For UI code changes, run the closest practical .NET build/test command and manually exercise the changed view when possible.

Suggested checks depend on the scope:

- Build the affected solution/project when practical.
- Verify XAML compiles and bindings resolve.
- Manually open the changed page/window if the change is visual.
- Check logs for startup or navigation errors.

For Starward project generation/build validation, use the repository script:

```powershell
./build.ps1
```

When the user explicitly asks to **build**, **构建**, **打包**, **publish**, or requests final project build validation, this script is mandatory. Do not replace it with ad-hoc `dotnet build` commands. `dotnet build` is allowed only for quick intermediate compile checks, contract-test support, or diagnosing a failed `build.ps1` run, and the response must label it as such. Do not use JavaScript package-manager checks as Starward UI quality gates.

## Authorized Desktop Validation

- 桌面验证按主人的具体授权范围执行；先保存含前置条件、操作、期望、状态和证据的清单，再逐项执行。账号扫码、安装更新、启动游戏、覆盖区服文件和真实记录写入分别确认。
- 候选记录源码提交、实际二进制路径、Debug/Release、SDK、显示版本、数据目录及缓存共享范围。优先使用 `local-data/` 内独立空数据库；私有截图、窗口树和日志保存在该忽略目录，项目记录只引用脱敏结论与相对证据文件名。
- 桌面工具按各自当前指南操作：Orca 使用 `skills get computer-use --json`，agent-desktop 使用 `skills get platform`。先枚举窗口，再取新鲜控件树和截图，动作后复读状态。Orca 坐标使用窗口本地坐标并按 `screenshot.scale` 换算；agent-desktop `mouse-click --xy` 使用绝对屏幕坐标，结合窗口 bounds 与 DPI 定位。
- agent-desktop 的 ref 随 snapshot 更新；语义操作遇到同名控件歧义时保留原始错误。重试或替代动作按 `disposition.retry` 判断；unknown/unsafe 后先观察实际状态。物理输入须获得针对验证窗口的明确授权，再使用 `--headed`。2026-12-07 案例中，菜单选择使用 SelectionItemPattern；覆盖层无名按钮与单选控件经授权后使用物理输入并复读状态，证据见 [整合候选桌面报告](../../../tasks/2026-12-07-integration-upstream-desktop/desktop-report.md)。
- 工具动作响应与产品结果分别核对：页面文本、控件启用状态和截图是断言依据；工具异常、部分覆盖和暂缓项分别记录。UI Automation 可以读取被覆盖的底层页面，布局可见性需同时核对截图；设置持久化、临时游戏导航与固定游戏恢复各自断言。UI Automation 可辅助读取边界及启用状态。
- 布局覆盖记录物理尺寸与 DPI。游戏卡片在有限宽纵向 `ScrollViewer` 中使用 `cc:WrapPanel` 换行，卡片保持 192×108 DIP、横纵间距 16 DIP；外层禁用横滚，卡片、内测开关与统计按纵向排列，统计区独立横滚。顶部已选图标栏保持用户固定顺序。2026-10-29 的网格需求替代此前横排和竖轮转横滚方案；历史1800×1014/144 DPI裁切证据见 [测试报告](../../tasks/2026-10-28-orca-desktop-validation/report.md)。源码静态检查与编译、桌面交互结果分别记录。
- 收尾按测试 PID 检查日志；公共资源错误与主页面可用性分别报告。完整打包、已登录数据及真实安装态保持各自的验收边界。

## Game Selector Catalog and Local Servers

- 根目录 `game-selector.config.json` 是基线卡片顺序、本地服务器身份、名称与已知 exe 的单一参数来源，经 `Starward.Core` 复制到输出及发布目录；加载错误直接暴露。固定基线为星布谷地、崩坏：因缘精灵、绝区零、崩坏：星穹铁道、原神、崩坏3，其后为现有鹰角游戏，API 后续新家族按发现顺序追加。
- hyg/pp、abc/hna 各自归为一个展示家族；已有固定项继续保留原 GameBiz。图标、海报与艺术字沿用同族 HoYoPlay 展示元数据，缓存缺失时沿用现有标题展示规则；公开预约元数据中的 ID 只用于展示，正式包体 ID 白名单保持原样。
- 本地服务器（包含内测服）以各自 GameBiz 保存路径、自定义启动与参数。GameId 保持 null，导航仅开放启动页；已知 exe 复用目录定位、进程检测和时长记录，exe 未确认的新游戏使用现有自定义启动入口，进程检测与时长待 exe 证据补齐。
- “显示内测服”持久化且默认关闭，控制候选区服菜单与对应安装列表；切换后重新构建列表，已固定的内测项、当前选择与本地启动配置保持。具体身份与区服名称以根参数文件为准。
- 实施依据见 [网格与内测服任务](../../../tasks/2026-10-29-game-selector-grid-beta/task.md)。2026-10-29 已完成源码静态检查、SDK 10.0.203 的 x64 Release 主程序发布及两份根参数复制核对；获准补齐原生工具链后，完整 `build.ps1` 返回 0 并生成便携 ZIP，根启动器、version.ini、包清单与包内参数副本静态核对通过。全部测试与桌面运行保持未执行；产物和命令证据见 [重新打包任务](../../../tasks/2026-10-29-release-repackage/task.md)。

## UI Code Quality

- Keep page code-behind focused on lifecycle, event handling, binding setup, and view-specific glue.
- Put reusable business logic in services or feature classes, not XAML event handlers.
- Follow existing `PageBase` lifecycle methods when a page already uses that convention.
- Clean up subscriptions, timers, and long-running work in unload/disposal paths.
- Prefer generated MVVM properties and commands where nearby code uses CommunityToolkit.Mvvm.

## XAML Quality

- Prefer binding to named properties over manipulating many controls imperatively.
- Keep layout readable: split complex UI into controls when it becomes hard to reason about.
- Avoid hard-coded colors and dimensions unless they match existing local practice.
- Preserve localization, text wrapping, keyboard behavior, and theme compatibility.

## Async and Responsiveness

- Do not block the UI thread with network, file, database, or process work.
- Use async service methods where existing code supports them.
- Surface loading, disabled, and error states in the UI when an operation can take time.
- Log unexpected failures through existing logging patterns rather than silent UI failure.

## Screenshot Capture Quality

- Treat `CanvasBitmap.CreateFromDirect3D11Surface(...)` as a driver/device compatibility boundary. `COMException` with `HResult == 0x88990003` (`D2DERR_UNSUPPORTED_OPERATION`) means Direct2D rejected the captured surface, not that the whole screenshot operation must fail.
- When HDR or advanced-color capture uses `R16G16B16A16Float`, preserve that path when it works. If Direct2D rejects the surface, retry once with `DirectXPixelFormat.R8G8B8A8UIntNormalized` and log the downgrade with non-sensitive window/monitor context.
- Do not catch all `COMException` values as screenshot fallbacks. Unknown capture/device failures must keep flowing through the existing logged error UI.
- If a helper returns a `CanvasBitmap` after disposing a capture frame, first copy the image into an owned `CanvasRenderTarget` so the caller does not depend on a released frame surface.

## Accepted Project Realities

Do not mechanically flag these as violations when they match existing patterns:

- `null!` for XAML lifecycle fields or unload cleanup.
- `GetService<T>()!`/`GetLogger<T>()!` retrieved through `AppConfig`.
- Selected fallback behavior documented in backend error-handling guidance.

## Quick Reference

| Concern | Starward Check |
| --- | --- |
| Build quality | .NET build/test path, not pnpm/npm |
| UI state | Observable properties, commands, bindings |
| Lifecycle | `Loaded`/`Unloaded`, `PageBase.OnLoaded()`/`OnUnloaded()` |
| Long work | Async service calls, no UI thread blocking |
| Visual consistency | Existing XAML resources and controls |

## Real Reference Files

- `src/Starward/Frameworks/PageBase.cs`
- `src/Starward/Features/ViewHost/MainView.xaml.cs`
- `src/Starward/Features/ViewHost/MainWindow.xaml.cs`
- `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs`
