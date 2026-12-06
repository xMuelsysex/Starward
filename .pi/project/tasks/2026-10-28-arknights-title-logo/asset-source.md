# 明日方舟艺术字素材来源

本文件记录2026-10-28首版提取与转换。主人后续要求与米家尺寸一致，现行输出尺寸与缩放由 [2026-10-29素材记录](../2026-10-29-hypergryph-logo-sizing/asset-source.md) 负责，下述768×432为历史首版。

- 官方页面：<https://ak.hypergryph.com/>。
- 获取日期：2026-10-28，本机 +08:00；页面使用的标题 SVG 元素 ID 为 `svg_def-title_arknights`，所在 SVG 的 `viewBox` 为 `0 0 254 119`。
- 源元素为一个 `path`，`fill-rule="evenodd"`、`fill="currentColor"`。使用原始轮廓，转换时指定白色填充并保留透明背景。
- 入库文件：`src/Starward/Assets/Image/logo_arknights.png`，PNG 768×432、18,847 字节。16:9 画布对应现有 192×108 DIP 卡片的 4 倍尺寸；图案宽 576px（画布的75%），按原始比例居中，不拉伸字体。
- 转换：Windows 原生 PowerShell 加载 `PresentationCore` / `WindowsBase`，WPF `Geometry.Parse('F0 ' + path.d)` 保留 evenodd，`DrawingVisual` 绘制白色轮廓，`RenderTargetBitmap(Pbgra32)` 与 `PngBitmapEncoder` 输出。转换发生在开发期，应用运行无需请求官网或增加依赖。
- 官网原始 HTML、提取 SVG、转换脚本及编译日志保存在忽略目录 `local-data/artwork/2026-10-28-arknights-logo/`，公开来源与转换参数由本文件负责。
- 使用位置：游戏选择器卡片现有 Logo 层，明日方舟官服/B服按游戏家族共用。缩略图、方形图标及其他游戏素材保持原样。
- 此记录确认素材的第一方来源；官网公开内容的再分发许可沿用项目既有待确认状态。
