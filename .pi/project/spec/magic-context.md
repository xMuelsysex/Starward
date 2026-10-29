# Magic Context 维护

## 配置与数据归属

- Magic Context 的个人配置位于 `C:/Users/Muelsyse/.config/cortexkit/magic-context.jsonc`；项目可在 `.cortexkit/magic-context.jsonc` 覆盖。按已安装扩展的 schema 维护，凭据保留在既有模型提供方配置，项目资料仅记录非敏感选项。
- 扩展0.49.25在共享路径均缺失时兼容旧 Pi 位置：用户 `~/.pi/agent/magic-context.jsonc|.json` 与项目 `.pi/magic-context.jsonc|.json`。定位问题先确认实际加载来源，避免维护多份有效配置。
- 本机数据库为 `~/.local/share/cortexkit/magic-context/context.db`，日志为 `%TEMP%/pi/magic-context/magic-context.log`。排障使用只读查询和脱敏日志；保留原始会话、记忆和数据库。

## 自动历史压缩

- 标签注入、工具输出清理、记忆检索和 Historian 自动历史压缩是独立能力。前几项正常时，仍需核对 Historian 的配置与运行记录。
- Pi 的 `historian.pi.model` 缺失会关闭 Historian 调度。2026-10-29的本机修复新增以下用户配置，沿用已经注册的模型路由：

  ```json
  {
    "enabled": true,
    "historian": {
      "pi": {
        "model": "magpie/workbuddy-ai/deepseek-v4.1-flash",
        "thinking_level": "high"
      }
    }
  }
  ```

- 此配置只启用历史压缩，保持既有压缩阈值、模型窗口、Dreamer、认证和扩展源码原样。模型路由不可用时保留错误并确认处理方式，不自动改路由或追加 fallback。
- 该版本支持配置热加载。本次日志已记录配置重载、Historian调度、摘要解析/校验与成功发布；无需为此重启应用。后续版本以实际加载日志为准。

## 证据与故障判断

1. `registered historian trigger: DISABLED` 且无历史运行记录，说明调度前置条件缺失；核对有效模型设置与注册状态。
2. 配置JSON可解析只证明格式；观察自然请求触发后的加载日志、模型运行记录和摘要发布结果，分别确认各环节。
3. Historian发布日志与数据库 `historian_runs.status=success`、compartments数量增长共同证明压缩恢复。首批成功后允许后台分批继续处理，保留尚在进行的状态。
4. 包依赖由Pi宿主加载。脱离宿主直接导入内部bundle可能缺少宿主注入的依赖；本次独立导入遇到 `@earendil-works/pi-tui` 的 `ERR_MODULE_NOT_FOUND`，宿主的实际热加载与发布记录已成功。保留这个诊断，按实际运行路径判断扩展状态。

本次未清库、改写会话、强制全历史重算或运行测试。依据与提交范围见 [修复任务](../tasks/2026-10-29-magic-context-historian/task.md)。
