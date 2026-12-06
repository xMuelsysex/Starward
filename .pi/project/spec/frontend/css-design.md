# WinUI/XAML Styling Guidelines

> Starward frontend styling means WinUI 3 resources, XAML layout, controls, and code-behind conventions. It is not CSS, Tailwind, BEM, or browser DOM styling.

## Actual Scope

Use this guide when changing visual layout, XAML resources, reusable controls, or page-level UI styling under `src/Starward`.

## XAML Organization

- Keep page-specific layout in the page `.xaml` file.
- Keep reusable behavior in `UserControl`, `Control`, or existing helper classes when nearby code already follows that pattern.
- Prefer existing resource keys, styles, converters, and controls before adding new ones.
- Keep code-behind focused on lifecycle, events, and binding glue; avoid moving service/business logic into visual event handlers.

## Layout Rules

- Use WinUI layout panels intentionally: `Grid` for structured regions, `StackPanel` for simple flows, and `ItemsRepeater`/list controls where existing pages use them.
- Avoid hard-coded positioning unless the design explicitly needs it.
- Check resizing, localization, and text wrapping when changing row/column definitions.
- Keep alignment decisions in XAML rather than duplicating them in code-behind.
- For empty/loading states below a header or command area, check visual centering in the real page, not only mathematical centering inside the remaining content area.
- Prefer local padding/margin/row adjustments over fragile window-height calculations.

## Resources and Theme Values

- Prefer existing theme resources and app resources over ad-hoc colors.
- Add new resource keys only when the value is reused or represents a stable UI concept.
- Keep light/dark theme behavior in mind; do not hard-code colors that break one theme.
- Avoid introducing web-style design token systems unless the project already has an equivalent XAML resource pattern.

## Cross-Game Presentation Parity

- 主人明确展示需求为卡片名称艺术字，2026-10-29追加明日方舟尺寸对齐、终末地艺术字和区服头像。两款游戏使用官方透明标题Logo，复用HoYoPlay卡片的Logo层和悬停动画；背景、公告仍按各自授权推进。
- 游戏图标、透明标题Logo、卡片缩略图、全屏背景与渠道角标分别定义用途。此前将名称Logo问题解读为“方形图标加载失败”，主人已澄清为名称展示；后续按具体槽位判断，避免扩大范围。
- `GameBizDisplay.LogoUrl`优先采用HoYoPlay远程Logo，明日方舟/已知终末地按游戏家族共用各自的内置艺术字；文字可见性由最终Logo来源决定，防止艺术字与普通标题重叠。
- 艺术字的“字号”按可见轮廓衡量。2026-10-29以公开HoYoPlay素材为参照，采用416×234透明画布，鹰角字形在208×100px包围盒内等比居中；192×108 DIP卡片上最大96×46.15 DIP。白色官方SVG轮廓保持原比例，公共XAML及米家素材保持原样。尺寸依据、各游戏实际轮廓和来源统一见 [素材记录](../../tasks/2026-10-29-hypergryph-logo-sizing/asset-source.md)。
- 游戏及渠道身份继续以GameBiz为准，HoYoPlay远程GameInfo与鹰角能力注册表沿用原职责。2026-10-29本地Debug UI/XAML编译通过，两张Logo已复制输出；运行时观感尚未验收，见 [尺寸与终末地艺术字任务](../../tasks/2026-10-29-hypergryph-logo-sizing/task.md)。
- 两款鹰角游戏的已知中国服使用森空岛图标、B服复用既有B站图标，替换CN/B文字覆盖层；共享 `GameBizIcon.ServerIcon` 同步区服菜单、当前角标、固定栏、安装统计和启动设置。隐藏的Global保留原GL文字及透明图，米家区服规则保持原样。来源与范围见 [区服头像任务](../../tasks/2026-10-29-hypergryph-channel-icons/task.md) 及 [素材记录](../../tasks/2026-10-29-hypergryph-channel-icons/asset-source.md)。
- [展示对齐建议方案](../../tasks/2026-10-28-hypergryph-visual-parity/proposal.md)的其余内容保持待确认提案；素材映射收敛、卡片重新构图、背景视频和纯公告改动均未获本轮实施授权。

## Skland Page Consistency

- 主人于2026-10-29要求森空岛前端与现有Starward一致。`SklandPage` 的明日方舟/终末地官服和B服共享主题卡片、原生操作控件与角色模板；以GachaLogPage标题区、GameRecordPage原生侧栏及现有WinUI主题资源为参照。
- 页头44 DIP，标题20 DIP加粗，左右外距24 DIP；内容间距16 DIP、卡片圆角8 DIP，卡片/分隔线/文字颜色引用ThemeResource。保留主题强调色，移除页面独立工业配色、方括号标题、条码及固定深浅底名牌。
- 终末地八模块使用 `NavigationView` 本地切换、原生选中态与自适应收起；`PaneDisplayMode=Auto`，阈值640/1000 DIP、展开宽220 DIP。明日方舟隐藏侧栏和展开按钮，保持纵向概览/统计/角色。共享页头的刷新、扫码/重新登录与脱敏状态文字在各模块均可见。
- 卡片数据区使用单一外层纵向滚动，统计项与筛选栏按可用宽度换行；角色GridView复用248 DIP卡片和56 DIP头像，关闭内部滚动。影拓丰碑类别使用原生ComboBox双向绑定，选中值是筛选唯一状态；空角色、未登录和不支持态分别展示。
- 数值继续消费SklandService投影：账号收藏保留在角色档案、地区资金/上限保持展示、探索比例使用已有Detail、进度使用原生ProgressBar。页面仅处理显示选择与绑定；扫码认证、渠道选择、临时凭据、刷新和数据映射契约由 [森空岛合约](../backend/skland-arknights-profile.md) 负责。
- 2026-10-29的独立目录Debug UI/XAML中间编译通过；运行中的旧程序保持原样。桌面主题/宽窄窗口、登录及数据模块行为尚未验证，旧工业样式契约断言未同步；命令、候选路径与边界见 [改版任务](../../tasks/2026-10-29-skland-starward-ui/task.md)。

## HoYoShade Management Page

- HoYoShade-Hub功能在Starward原生 `ShadePage` 中整合，使用现有PageBase、主题卡片和原生控件；六个Pivot承载安装/更新、效果/预设、启动/插件、诊断/修复、网络及备份。首次初始化以安装页内欢迎卡片和一键安装入口呈现。
- 标题行44 DIP、左右外距24 DIP、卡片圆角8 DIP，颜色来自ThemeResource。页级InfoBar统一报告结果，顶部任务进度/取消位于禁用的内容Pivot外；定时校时有独立停止入口并在离页取消。
- 当前区服的已保存档案与页面选择区分：安装新版本仅更新管理选择，用户明确保存后更新启动绑定。失败/取消只报告实际结果，部分已完成版本保留并可重新选择。
- 运行副作用、网络诊断隐私、删除/恢复和校时在操作前明确提示范围。2026-10-29中间UI/XAML编译通过，桌面布局和行为保持待验；领域规则由 [HoYoShade集成合约](../backend/hoyoshade-integration.md) 负责，证据由 [完整迁移任务](../../tasks/2026-10-29-hoyoshade-full-parity/task.md) 负责。

## Reusable Controls

When creating or modifying reusable controls:

- Use `DependencyProperty.Register` for bindable public properties.
- Keep dependency property names and default values explicit.
- Follow existing controls under `src/Starward/Controls`.
- Document non-obvious visual behavior in comments only when the reason is not clear from XAML.

## Interaction and Accessibility

- Use WinUI controls that already provide keyboard and accessibility behavior when possible.
- Preserve focus behavior when replacing controls or dialogs.
- Keep loading and disabled states visible to users.
- Do not block the UI thread with synchronous long-running work.

## Quick Reference

| Need | Starward Guidance |
| --- | --- |
| Page layout | XAML panels and resources |
| Reusable visual element | `UserControl`/control + dependency properties |
| Theme value | Existing WinUI/app resource first |
| State-driven UI | Bind to observable C# properties |
| Browser CSS pattern | Treat as obsolete template residue |

## Real Reference Files

- `src/Starward/Controls/ColorfulTextBlock.xaml.cs`
- `src/Starward/Features/ViewHost/MainWindow.xaml.cs`
- `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs`
- `src/Starward/Features/Setting/AdvancedSetting.xaml.cs`
