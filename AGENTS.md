# Starward 开发指南

## 项目概览

Starward 是基于 C#/.NET 10、WinUI 3 和 XAML 的 Windows 第三方游戏启动器。共享游戏模型与客户端在 `src/Starward.Core/`，主界面和功能服务在 `src/Starward/`，管理员侧车在 `src/Starward.RPC/`。

## 开发资料

- 先读 `.pi/project/README.md` 和相关 `.pi/project/spec/` 合约。
- 工程知识库入口：`docs/knowledge/00-Index.md`。
- 历史研究、PRD、实现和验证附件：`.pi/project/tasks/`。
- 原 Trellis、Serena、Claude、Codex 框架已移除，不运行历史资料中的旧工具命令。
- Magic Context 配置、自动历史压缩与排障依据见 `.pi/project/spec/magic-context.md`。
- 安装完成交接、UI 扫描所有权及统计快照等价条件见 `.pi/project/spec/shared/runtime-work-ownership.md`。

## 常用命令

- 快速契约检查：先执行下面的 x64 UI 编译（测试需要反射加载主程序和 RPC 程序集），再运行 `dotnet run --project src/Starward.ContractTests`。
- 快速 UI 编译：`dotnet build src/Starward/Starward.csproj -p:Platform=x64 -v:minimal`。
- 用户要求完整构建／打包时：`./build.ps1 -Architecture x64`，不要用快速编译冒充。
- SDK 版本以 `global.json` 为准；需要相应 Windows SDK、Visual Studio C++ 和 .NET 桌面工具链。

## 关键约定

- 沿用现有功能目录、CommunityToolkit.Mvvm、`AppConfig` 服务获取和日志模式，数据库使用 Dapper 与 SQLite。
- `GameBiz` 是跨功能持久化身份；仅 HoYoPlay 游戏拥有 `GameId?`。外部游戏能力以 `HypergryphGameRegistry` 和相关合约为准。
- 不修改无关业务代码，不撤销用户修改。完成前按当前授权范围执行检查及 `git diff --check`。
- 真实账号数据统一放在 Git 忽略的 `local-data/`；不得提交数据库、token、cookie 或真实私有响应。
- `build/`、`bin/`、`obj/` 可重建；不可据目录名直接删除其运行数据，应先检查并保留。

## 分支工作约定

- 后续开发默认直接在 `main` 分支进行；创建或切换分支仅按主人明确指示执行。
- 保留其他任务和用户的工作区改动；遇到改动冲突时保留现场并报告，由主人决定处理方式。
- 合并和推送按当次明确授权执行；本地自动提交授权与推送授权分别管理。

## 自动提交约定

- 每次更改完成并完成当前授权范围内的检查后，自动创建本地 Git commit，无需再次请求提交确认；代码、配置、文档和素材修改均适用。
- 一个提交对应一个逻辑变更集。提交前读取实际 diff、暂存内容和近期提交风格，按明确路径暂存本轮文件，保留其他任务和用户的工作区修改。
- 检查失败、工作区冲突或提交失败时，清晰报告原因，处理完成后再提交；未执行或受限的检查如实记录。
- 自动提交仅授权本地 commit；推送、tag、Release 和部署分别确认，测试、构建、真实数据及系统操作继续遵循各自授权。
