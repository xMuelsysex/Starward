# 测试 Trellis 任务

## Goal

验证 Trellis 任务创建流程是否能正常生成任务目录、任务元数据和基础规划文档。

## User Value

- 确认 `.trellis/scripts/task.py create` 可在当前仓库中正常工作。
- 提供一个低风险、无代码实现的测试任务样例。
- 便于后续检查任务列表、任务状态和任务归档流程。

## Requirements

- 任务保持 `planning` 状态，不进入实现阶段。
- 不修改产品代码、数据库迁移或构建配置。
- 保留默认生成的 `task.json`、`prd.md`、`implement.jsonl`、`check.jsonl` 等基础 Trellis 文件。
- `prd.md` 明确说明此任务仅用于测试任务创建流程。

## Acceptance Criteria

- [x] 创建测试任务目录 `.pi/project/tasks/05-18-test-trellis-task/`。
- [x] `task.json` 存在，且任务状态为 `planning`。
- [x] `prd.md` 存在，并描述测试目标、约束和验收标准。
- [ ] 如需清理，可由用户后续确认后归档或删除该测试任务。

## Out of Scope

- 不启动任务实现。
- 不执行构建、测试或代码变更。
- 不提交 git commit、不创建分支、不推送远端。
