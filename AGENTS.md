# Starward 开发指南

## 项目概览

Starward 是基于 C#/.NET 11、WinUI 3 和 XAML 的 Windows 第三方游戏启动器。共享游戏模型与客户端在 `src/Starward.Core/`，安装管线在 `src/Starward.GameInstall/`，主界面、功能服务与 `Features/RPC` 宿主在 `src/Starward/`。

## 开发资料

- 先读 `.pi/project/README.md` 和相关 `.pi/project/spec/` 合约。
- 工程知识库入口：`docs/knowledge/00-Index.md`。
- 历史研究、PRD、实现和验证附件：`.pi/project/tasks/`。
- 原 Trellis、Serena、Claude、Codex 框架已移除，不运行历史资料中的旧工具命令。
- Magic Context 配置、自动历史压缩与排障依据见 `.pi/project/spec/magic-context.md`。
- 安装完成交接、UI 扫描所有权及统计快照等价条件见 `.pi/project/spec/shared/runtime-work-ownership.md`。
- Mod 领域术语与目录级归属见 `CONTEXT.md`；五款游戏的加载环境、分阶段交付和证据边界见 `.pi/project/spec/backend/mod-integration.md`。

## 常用命令

- 快速 UI 编译：`dotnet build src/Starward/Starward.csproj -p:Platform=x64 -v:minimal`。
- 用户要求完整构建／打包时：`./build.ps1 -Architecture x64`，不要用快速编译冒充。
- SDK 版本以 `global.json` 为准；需要相应 Windows SDK、Visual Studio C++ 和 .NET 桌面工具链。

## 关键约定

- 沿用现有功能目录、CommunityToolkit.Mvvm、`AppConfig` 服务获取和日志模式，数据库使用 Dapper 与 SQLite。
- `GameBiz` 是跨功能持久化身份；仅 HoYoPlay 游戏拥有 `GameId?`。外部游戏能力以 `HypergryphGameRegistry` 和相关合约为准。
- 不修改无关业务代码，不撤销用户修改。完成前按当前授权范围执行检查及 `git diff --check`。
- 真实账号数据统一放在 Git 忽略的 `local-data/`；不得提交数据库、token、cookie 或真实私有响应。
- `build/`、`bin/`、`obj/` 可重建；不可据目录名直接删除其运行数据，应先检查并保留。

## 构建与运行候选绑定

- 涉及当前源码的完整打包或桌面验证时，记录构建输入的 HEAD、未提交差异和未跟踪输入，并核对构建期间输入保持一致；版本号与源码身份分别记录。
- 完整包使用 `build.ps1`，逐项保留 .NET 发布、原生 Launcher、根参数副本和归档结果。先生成洁净归档，再解压到独立验证目录；已有包及运行数据保持原位。
- 启动后记录实际应用进程 PID、可执行路径和启动时间，将截图、日志及操作结果绑定到该候选。根启动器路径、包名、版本号和构建成功各自只证明对应阶段。
- 旧候选证据保持其原始源码范围；新源码的运行结论需要对应的新候选。页面可达、空状态、真实操作及性能测量分别报告，未覆盖项明确标记。
- 检查和测试继续遵循当次授权；独立 `UserDataFolder` 的隔离范围及共享缓存、WebView2、日志和自动网络请求应在报告中注明。

## 分支工作约定

- 后续开发默认直接在 `main` 分支进行；创建或切换分支仅按主人明确指示执行。
- 保留其他任务和用户的工作区改动；遇到改动冲突时保留现场并报告，由主人决定处理方式。
- 合并和推送按当次明确授权执行；本地自动提交授权与推送授权分别管理。

## 自动提交约定

- 每次更改完成并完成当前授权范围内的检查后，自动创建本地 Git commit，无需再次请求提交确认；代码、配置、文档和素材修改均适用。
- 一个提交对应一个逻辑变更集。提交前读取实际 diff、暂存内容和近期提交风格，按明确路径暂存本轮文件，保留其他任务和用户的工作区修改。
- 检查失败、工作区冲突或提交失败时，清晰报告原因，处理完成后再提交；未执行或受限的检查如实记录。
- 自动提交仅授权本地 commit；推送、tag、Release 和部署分别确认，测试、构建、真实数据及系统操作继续遵循各自授权。
