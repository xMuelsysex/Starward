# 鹰角游戏展示向 HoYoPlay 对齐：方案调研

## 目标与决策

- 主人反馈鹰角游戏展示缺少图标，要求“先给我一个方案，尽量向hoyoplay靠齐”。本轮仅只读调研与方案/规范记录，不改业务源码、资产或配置，不执行构建、测试或桌面操作。
- 以当前Starward中HoYoPlay游戏的显示模板/交互为对齐基线；首批范围为明日方舟、明日方舟：终末地的官服/B服。Global维持隐藏，已验证业务能力保持原样。
- 已确认两游戏的icon/thumbnail/bg素材在源码与最新编译输出中均存在，且本地可解码；`GameBizIcon` 与 `GameBizDisplay` 已声明对应URI。卡片 `LogoUrl` 仅由HoYoPlay `GameInfo` 提供，鹰角返回透明占位，这是确定缺口；用户所指图标缺失的具体位置与运行时根因尚待定位。
- 方案方向：先打通图标真实渲染链路，再补官方透明Logo及独立卡片构图；沿用现有选择器/启动页/背景/公告组件，逐项对齐素材、渠道标识和已有状态。仅在现有映射重复处收敛一份薄的本地品牌素材映射；保留HoYoPlay远程元数据、鹰角GameBiz身份与能力注册表各自职责。
- 新方案细节为建议，待主人确认实施。既有横滚与视频DTO修改、资料迁移等工作区变更保持原样。

## 计划

1. 读取当前规范、近期任务、原始素材来源与显示实现，核实源码/bin资源（完成）。
2. 并行只读核对图标加载链和启动页可见差距，由主会话抽查关键证据（完成）。
3. 输出范围、素材策略、实施顺序、验收项与风险；回写任务和既有规范入口（完成，收尾静态检查见下）。

## 验证记录

- 原生PowerShell只读列举 `src/Starward/Assets/Image` 与当前Debug输出对应目录：icon_arknights.jpg、icon_endfield.jpg、thumbnail_arknights.jpg、thumbnail_endfield.jpg、bg_arknights.png、bg_endfield.jpg 均存在。
- `functions.read` 解码两图标及既有测试截图，确认图标文件内容可读；历史截图曾显示终末地左上角图标，证据范围仅为历史候选。
- `GameBizDisplay.LogoUrl` 在没有GameInfo时为Transparent；`ShowNameFallback` 同时为true，当前鹰角卡片靠文字显示名称。`CachedImage` 对ms-appx使用BitmapImage直读，与网络图片缓存支路分离。
- 历史素材研究记录明日方舟官方标题为官网内嵌SVG，已有icon/thumbnail/bg来源可追溯，透明Logo尚未入包；素材可访问性及再分发许可本轮未重新确认。
- 主会话抽查 `AppBackground.UpdateGameBizBackgroundAsync`：当前GameBiz分支获取封面且只渲染静态文件，自定义视频进入静态替代路径；已存在的SetVideoBackgroundAsync可作为方案中的共用渲染依据。`GameBannerAndPost.ShowBannerAndPost`依赖Banners.Count，纯文章组显示存在确定缺口。
- 读取缩略图：明日方舟1080×608左上含烘焙Logo，终末地2780×1795约1.55:1；当前卡片192×108 DIP，建议独立16:9构图与透明Logo避免重叠/裁切。
- 方案已保存 `proposal.md`，既有 `frontend/css-design.md`记录用户目标及待确认状态；未将建议升级为已实施约定。
- 不运行任何测试、编译或桌面程序；不联网请求官方API/素材，不读取私有账号数据。`git diff --check`通过（已有 `.gitignore` LF→CRLF提示）；任务/方案/spec/流水/索引行尾检查通过，规范中的方案引用可解析。源码仍仅为此前3文件36行新增/12行删除的未提交修复，SDK/构建脚本/既有测试无diff，本轮未新增源码变更。

## 结论

原方案调研完成。主人后续澄清“图标”实际指明日方舟卡片的普通标题需要改为艺术字，已收窄范围并实施 [官方标题Logo](../2026-10-28-arknights-title-logo/task.md)。广义方案中的方形图标修复、渠道标识、构图、素材映射与视频/公告渲染建议继续待确认；方形图标加载故障不再作为本轮用户反馈定因。历史静态证据与本地读取保留各自边界。
