# 恢复 Trellis statusline 中的 developer 和任务计数

## Goal

让 Claude Code 状态栏的 Trellis 任务行恢复显示开发者标识与"我的"未完成任务数，最终格式：

```
[P1] 明日方舟启动器公告资讯 feed (planning) · Muelsyse · 3 task(s)
```

## Background

`~/.claude/settings.json` 的 `statusLine.command` 当前指向 `~/.claude/hooks/statusline-ccline-trellis.py`（2026-05-20 14:08 修改）。该 wrapper 把 info-line 完全委托给 `ccline.exe` 二进制渲染，自身仅输出 `[priority] title (status)[stale]`。`ccline` 是通用 statusline 渲染器，不感知 Trellis 的 `.developer` 文件和任务目录，因此 `· {developer} · {N} task(s)` 这两段消失。

旧脚本 `~/.claude/hooks/statusline.py`（2026-04-26）内含 `_get_developer()` + `_count_active_tasks()` 的拼接逻辑，但已不再被 `settings.json` 调用，并且其 count 口径为"全部 active"，与目标"mine"口径不一致。

## Scope

- **In scope**：仅修改 `~/.claude/hooks/statusline-ccline-trellis.py`。
- **Out of scope**：
  - 不动 `settings.json`（command 路径保持不变）。
  - 不动 `~/.claude/hooks/statusline.py`（保留作为历史参考）。
  - 不修改 `ccline.exe` 渲染逻辑。
  - 不修改任何 `.trellis/` 项目内文件（只读取 `common/` 模块）。

## Requirements

### R1 数据源（复用 Trellis 官方模块）

- 沿用现有 `sys.path.insert(scripts_dir)` 模式，从 `.trellis/scripts/common/` 导入：
  - `iter_active_tasks(tasks_dir)` 来自 `common.tasks`
  - 读取 `.developer` 的官方函数（如 `common.developer.get_developer` 或等价 API；若 API 不存在则退化为读 `.developer` 文件并解析 `name=` 行）。
- import 失败时不抛错，静默退化为不显示这两段。

### R2 count 口径："我的"未完成任务

- 计入条件：`t.assignee == developer && t.status != "done"`。
- 与 `.trellis/scripts/common/session_context.py` 的 `MY TASKS` 段口径完全一致（参考 `session_context.py:611-615`）。

### R3 拼接规则

- 在 wrapper 的 `_build_task_line()` 返回字符串末尾追加片段，最终顺序：
  `[priority] title (status)` + (stale 标记，若有) + ` · {developer} · {N} task(s)`。
- 分隔符使用灰色 ANSI dot：` \033[90m·\033[0m `（与旧脚本 `SEP` 一致）。
- developer 与 count 本身使用 plain text，不额外着色。
- 单复数固定使用字面量 `task(s)`，不做语法适配。

### R4 缺失值处理

- developer 解析为空字符串或 `unknown` 时，**两段都不拼**（静默省略），task_line 退化为现有 `[priority] title (status)[stale]`。
- developer 存在但 count 为 0 时，仍拼 `· {developer} · 0 task(s)`（说明当前用户尚无未完成任务，本身是有效信息）。
- 当 `_build_task_line` 因 `task_ref` 缺失而返回 `None` 时，整行不打印（保持现状），**不**单独输出 developer/count 行。

### R5 兼容性

- 非 Trellis 项目（`_find_trellis_dir` 返回 `None`）时行为不变，仅运行 ccline。
- Trellis 模块 import 失败时不影响 ccline 输出，statusline 仍可用。
- 不引入任何新依赖（标准库 + 已有 `common.*` 模块）。

## Acceptance Criteria

- [ ] **AC1**：当前 Starward 项目下，statusline 任务行显示为：
      `[P1] 明日方舟启动器公告资讯 feed (planning) · Muelsyse · 3 task(s)`（颜色：青色 `[P1]`、白色 title、黄色 `(planning)`、灰色 `·`）。
- [ ] **AC2**：手动构造 `.developer` 缺失场景（临时重命名）后，任务行退化为 `[P1] title (planning)`，不再出现 `· · 3 task(s)` 等空段。
- [ ] **AC3**：手动构造 active task 为 stale 场景，输出顺序为 `[P1] title (status) [stale] · Muelsyse · N task(s)`。
- [ ] **AC4**：在非 Trellis 目录（如 `~`）下运行 wrapper，仅有 ccline 一行输出，无报错、无空白任务行。
- [ ] **AC5**：手动构造 `common.tasks` 或 `common.developer` import 失败场景（临时移走文件），wrapper 不崩溃，task_line 退化为现有格式或省略，ccline 行正常。
- [ ] **AC6**：count 数值与 `python .trellis/scripts/get_context.py --mode session` 输出中 `Active tasks (mine): N total` 的 N 严格一致。

## Validation Commands

```bash
# 模拟 Claude Code 调用 statusline（提供最小 cc_data）
echo '{"cwd":"D:/github/Starward","model":{"display_name":"opus"},"context_window":{"used_percentage":10,"context_window_size":1000000},"cost":{"total_duration_ms":60000}}' | python ~/.claude/hooks/statusline-ccline-trellis.py

# 对比 mine count 真值
python .trellis/scripts/get_context.py --mode session | grep -i "Active tasks (mine)"
```

## Notes

- 本任务为轻量级，PRD-only；无需 `design.md` / `implement.md`。
- 实现单点改动：`~/.claude/hooks/statusline-ccline-trellis.py` 一个文件。
- 共识来源：本 session 内 `/grill-me` 5 轮一对一确认（recovery / count 口径 / 数据源 / 缺失处理 / stale 位置 + 分隔符样式）。
