# Starward 项目资料

这里集中保存有效开发规范、研究附件和任务记录，不依赖 Trellis、Serena 或其他 AI 工具框架。

## 入口

- [开发规范](spec/README.md)：当前 C#/.NET、WinUI、数据持久化及外部游戏提供方合约。
- [知识库](../../docs/knowledge/00-Index.md)：架构速记、学习笔记、项目时间线和来源索引。
- [项目速记](memories/core.md)：从旧 Serena 配置中提取的项目事实和约定。
- [任务资料](tasks/)：保留 PRD、设计、实现说明、验证记录、JSON/JSONL 和研究脚本。
- [开发日志](workspace/)：原始会话与工作记录。

## 使用约定

- `spec/` 是现行规范；`tasks/`、`workspace/` 是原始历史资料，不把历史计划当成已完成事实，也不再执行其中提及的旧工具命令。
- 已移除明确标为 Retired 的 Electron/React 模板占位文档；历史记录中的旧路径和工具名称仅供追溯。
- 资料原位置 `.trellis/spec`、`.trellis/tasks`、`.trellis/workspace` 已分别迁入本目录；原 Obsidian vault 已迁到 `docs/knowledge/`。
- `.pi/project/` 可纳入版本控制，`.pi/settings.json` 等本地配置仍忽略。账号数据库、配置、真实导入文件与手工样例统一保存在 Git 忽略的 `local-data/`。
- 不执行研究脚本获取真实账号数据；不将 token、cookie、数据库、真实 API 响应或私有截图加入文档。

## 知识库索引维护

从仓库根目录运行：

```powershell
python .pi/project/tasks/06-04-build-complete-project-obsidian-knowledge-base/generate_obsidian_indexes.py
```

该脚本读取本地 Git 历史与本目录任务、规范，更新 `docs/knowledge/` 下的来源索引和时间线；执行前确认不会覆盖需要保留的手工修改。
