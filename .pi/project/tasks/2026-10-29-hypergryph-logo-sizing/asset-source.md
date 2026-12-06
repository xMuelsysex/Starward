# 鹰角卡片艺术字来源与显示尺寸

## 尺寸基线

2026-10-29 从公开 HoYoPlay `getGames` 接口获取 `data.games[].display.logo.url`，读取原神、星穹铁道、绝区零官方PNG，测量alpha≥16的可见轮廓。三张画布均为416×234；同一192×108 DIP卡片下的可见轮廓为：

| 游戏 | 原图可见宽×高(px) | 卡片可见宽×高(DIP) |
| --- | --- | --- |
| 原神 | 127×99 | 58.62×45.69 |
| 星穹铁道 | 184×100 | 84.92×46.15 |
| 绝区零 | 223×80 | 102.92×36.92 |

公开入口：<https://hyp-api.mihoyo.com/hyp/hyp-connect/api/getGames?launcher_id=jGHBHlcOq1&language=zh-cn>。实际URL和测量明细保存在忽略目录的 `hoyoplay-logo-bounds.json`；参考PNG保持在该目录，未加入应用。

本轮两款鹰角PNG采用相同416×234透明画布，可见轮廓按208×100px包围盒等比居中。对应卡片最大96×46.15 DIP，保持各自官方字形宽高比；公共XAML和米家图片尺寸保持原样。

## 明日方舟

- 来源：<https://ak.hypergryph.com/> 中 `svg_def-title_arknights` 官方标题path，viewBox为 `0 0 254 119`。沿用2026-10-28提取的原轮廓，细节见 [首次素材记录](../2026-10-28-arknights-title-logo/asset-source.md)。
- 新入库PNG：`src/Starward/Assets/Image/logo_arknights.png`，416×234、6,304字节，可见几何轮廓208×97.98px，卡片约96×45.22 DIP。
- 取代前一候选的768×432画布和75%宽度布局；本轮通过素材透明留白对齐尺寸，字体轮廓保持原样。

## 明日方舟：终末地

- 来源：<https://endfield.hypergryph.com/> 2026-10-29公开HTML，首个 `Header_logo__*` 首页链接内的SVG，viewBox为 `0 0 214 233`，一个无transform的path，fill-rule为evenodd、fill为currentColor。
- 采用该第一方透明标题轮廓，转换成白色字形；官网另有带光晕/装饰背景的619×889 PNG，未作为卡片素材使用。
- 新入库PNG：`src/Starward/Assets/Image/logo_endfield.png`，416×234、4,986字节，可见几何轮廓91.64×100px，卡片约42.30×46.15 DIP。竖排品牌造型保持官方比例，官服/B服按已知GameBiz共用。

## 转换和证据

- 原生PowerShell加载Windows内置WPF；`Geometry.Parse('F0 '+d)` 保留evenodd语义，使用几何Bounds测量并计算等比缩放，白色DrawingVisual绘制后由PngBitmapEncoder输出透明PNG。
- 运行应用无需请求官网获取这两张Logo，也没有新增依赖。品牌Logo与缩略图、方形图标、背景分别保持用途。
- 原始官网HTML、终末地SVG、参考图片、开发期转换脚本、`render-results.json` 和编译日志位于Git忽略目录 `local-data/artwork/2026-10-29-hypergryph-logos/`。
- 公开来源及开发期尺寸测量已确认；实际卡片观感与悬停效果保持待验。公开素材的再分发许可沿用项目原有待确认状态。
