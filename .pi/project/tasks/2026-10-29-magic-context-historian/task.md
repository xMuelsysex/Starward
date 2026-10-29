# 修复 Magic Context 自动历史压缩

## 目标与决策

- 主人反馈Magic Context不起作用，要求修复。本轮暂停游戏卡片网格/内测服任务，保持其工作区状态。
- 实际故障为Historian没有配置执行模型：扩展0.49.25已加载、标签/记忆/工具清理正常；日志多次输出 `registered historian trigger: DISABLED (configure the active harness's historian model in magic-context.jsonc)`，当前会话数据库中historian_runs与compartments均为0。
- 用户级与项目级共享配置均不存在。按已安装扩展的正式schema新增用户级 `C:/Users/Muelsyse/.config/cortexkit/magic-context.jsonc`，仅启用Historian并明确现有已配置的探子模型路由与thinking；不增配fallback、Dreamer、鉴权或压缩阈值。
- 模型沿用当前default/debugger角色文件 `magpie/workbuddy-ai/deepseek-v4.1-flash`，thinking high；已存在于本机模型注册表，不修改model/provider/凭据配置。
- 原数据库、会话、扩展代码、系统设置与Starward源码保持原样。原生PowerShell命令，数据库只读取证；禁止清空/直接写SQLite、强制全历史重算或运行测试。

## 计划

1. 核对扩展加载、正式配置路径、日志与会话压缩状态（完成）。
2. 用当前schema补齐最小Historian配置并由宿主热加载核对（完成）。
3. 观察自然请求中的配置生效/调度日志，分别记录配置修复和历史发布结果（完成）。
4. 更新维护规范及流水，明确路径提交本轮非敏感项目记录；用户级配置留在用户目录（记录与检查完成，本地提交见实际Git结果）。

## 验证记录

- README：用户级 `~/.config/cortexkit/magic-context.jsonc`，项目级 `<cwd>/.cortexkit/magic-context.jsonc`。数据库位于 `~/.local/share/cortexkit/magic-context/context.db`，日志位于 `%TEMP%/pi/magic-context/magic-context.log`。
- 2026-10-29 12:48:38Z仍记录Historian禁用；当前会话01a181a5-d270-721c-bbb6-1847eab44ef2的historian_runs=0、compartments=0、historian_failure_count=0，符合未调度而非运行失败。查询使用Node SQLite只读模式。
- 当前会话已存在正常标签变换和工具清理日志；上下文压力由活动usage遥测记录。本轮不修改模型窗口声明或插件的缓存逻辑。
- 用户级配置JSON解析通过，模型路由沿用现有注册项。脱离Pi宿主直接导入内部bundle时出现 `ERR_MODULE_NOT_FOUND: @earendil-works/pi-tui`；保留诊断，未修改包或依赖。实际宿主于13:07:47Z记录 `config reloaded gen=2`，13:07:54Z自然触发Historian。
- 13:08:21Z首批发布messages 1–16；后续发布17–37和38–64。只读SQLite确认3次incremental运行均为success、4个compartments、historian_failure_count=0、historian_last_error=null、compartment_in_progress=0。该观察证明配置已生效且实际摘要发布成功，无需重启；后续历史可继续自动分批处理。
- 更新 `.pi/project/spec/magic-context.md` 为本轮维护权威，根AGENTS.md增加入口；本地 `.pi/journal.md`追加流水。用户级配置及忽略的流水保留在本机；本轮Git范围仅为AGENTS.md、维护规范和本任务记录。
- 明确范围的 `git diff --check -- AGENTS.md`、三份记录行尾及任务链接检查通过；仅有已有LF→CRLF提示。暂存区进入本轮时为空，既有业务源码差异保持原样。按gencom读取实际暂存diff和近期提交风格后提交；未运行测试、构建或强制全历史重算。

## 结论

自动历史压缩已恢复：宿主热加载成功，自然请求触发Historian并已有3次成功运行、4段历史摘要发布。标签、记忆和工具清理继续工作，原始会话与数据库保持原样。无需重启应用，保留后台分批处理剩余历史的机制。

用户级配置位于 `C:/Users/Muelsyse/.config/cortexkit/magic-context.jsonc`，原文件缺失时新增；凭据、扩展代码和系统策略未修改。修复记录与索引作为独立本地提交，其他业务/资料迁移差异保持原样。游戏卡片网格/内测服任务继续暂停，未被本轮改动或宣告完成。
