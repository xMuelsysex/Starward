# 明日方舟视觉资源 provider 对齐 - Implementation

## Steps

1. 记录结论：当前不实现动态背景/缩略图，只记录公开契约和 future implementation boundary。
2. 更新 `.pi/project/spec/backend/hypergryph-launcher-content.md`：
   - 记录 `get_main_bg_image` request / response。
   - 记录 public CDN + `md5` 字段。
   - 明确静态 fallback 不可移除。
   - 明确 HoYoPlay 背景路径不变。
   - 明确未来实现必须 GameBiz-based，不能依赖 `CurrentGameId`。
3. 执行聚焦校验：
   - `git diff --check -- ".pi/project/spec/backend/hypergryph-launcher-content.md"`
   - 解析 `task.json`。
   - 搜索确认 Arknights static assets 和 `CurrentGameId == null` fallback 路径仍存在。
4. 只提交已跟踪 spec 文件。
5. 归档子任务并刷新父任务状态。

## Validation

- 本任务不修改 `src/` 运行时代码，因此不需要完整 build。
- 规格变更必须保持 Markdown 可读且无 whitespace error。
- Git 提交不得包含 `.pi/project/tasks` ignored 文件，也不得包含无关脏改。

