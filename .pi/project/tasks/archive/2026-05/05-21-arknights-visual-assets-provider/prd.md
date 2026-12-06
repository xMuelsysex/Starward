# 明日方舟视觉资源 provider 对齐

## Goal

评估是否将 Hypergryph `get_main_bg_image` 等公开视觉资源纳入 Starward provider。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P2

## Requirements

- 复核 P1 feed provider 能否复用为公开视觉资源 provider。
- 仅使用公开 CDN/API 资源，不依赖本地私有启动器 blob。
- 保持静态 fallback 资源，网络失败时不影响页面。

## Acceptance Criteria

- [x] 明确是否需要实现动态背景/缩略图。
- [x] 实现时 HoYoPlay 背景资源路径保持不变。

## Decision

- 当前结论：Deferred / Limited-Go。`get_main_bg_image` 是可公开验证的 Hypergryph 视觉资源来源，可以作为未来 GameBiz-based visual assets provider 的候选契约；本子任务不实现运行时动态背景或缩略图。
- 原因：现有 Arknights 启动器选择器和应用背景已有静态 bundled fallback；当前背景切换链路仍以 HoYoPlay `GameId` 为核心，Arknights 的 `CurrentGameId == null` 不应被强行映射到 HoYoPlay 背景资源路径。
- 后续实现必须保持静态 fallback 权威兜底，网络失败不得影响页面渲染。

## Out of Scope

- 解析加密/私有本地启动器文件作为运行时依赖。
