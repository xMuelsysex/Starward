# 项目目录与资料入口

## 源码与构建

| 路径 | 用途 |
| --- | --- |
| `src/Starward/` | WinUI 3 主程序、功能页面、服务和界面资源 |
| `src/Starward.Core/` | 游戏标识、提供方客户端和共享模型 |
| `src/Starward.GameInstall/` | 安装、更新、修复及 RPC 契约；宿主位于主程序 `Features/RPC/` |
| `src/Starward.Language/` | 本地化资源 |
| `src/Starward.Launcher/` | C++ 原生启动器 |
| `src/Starward.Setup/`、`src/Starward.Setup.Core/` | 安装、更新和发布模型 |
| `build.ps1`、`publish.cs`、`.github/workflows/` | 本地构建与 CI 发布入口 |

## 文档与本地资料

- 正式用户文档、多语言 README、本地化、隐私和第三方声明：`docs/`。
- [工程知识库](knowledge/00-Index.md)：架构、长期经验、学习笔记、时间线和来源索引。可将 `docs/knowledge/` 作为 Obsidian vault 打开。
- [项目开发资料](../.pi/project/README.md)：有效规范、完整研究／任务附件、项目速记和开发日志。
- 本地私有数据：`local-data/`，包含按原构建分组的数据库／配置，以及真实寻访文件和脱敏手工样例。由 Git 忽略，不要提交。
- Pi 本地设置：`.pi/settings.json`，仍保留且不跟踪。

旧 Trellis、Claude、Codex、Serena 等工具框架和重复备份已移除，独有项目资料已先迁出。`package.json` 和锁文件原本只安装 Codex CLI，不属于 Starward 构建依赖，已删除。业务源码、资源、解决方案与正式构建脚本未改动。

## 验证命令

```powershell
# 快速 UI 编译；当前架构已移除旧 ContractTests 工程
dotnet build src/Starward/Starward.csproj -p:Platform=x64 -v:minimal

# 完整构建／打包
./build.ps1 -Architecture x64
```

先安装 `global.json` 指定的 .NET SDK；完整应用构建还需要 Visual Studio 的 C++、.NET 桌面与 Windows SDK 工具链。`bin/obj` 和 `build/` 均为可重新生成的产物，不作为资料归档位置。

### 资料迁移时的历史验证范围

以下记录绑定迁移前的 .NET 10 源码。当前构建使用 `global.json` 指定的 .NET 11；最新整合验证以对应任务记录为准。

- 清理前：使用已有 UI 程序集运行契约检查通过；使用本机 .NET SDK `10.0.301` 从仓库外调用，契约测试项目重新编译通过。
- 清理后：60 个受 Git 跟踪的旧资料文件均有迁移目标；70 个 JSON、138 个 JSONL、38 个知识库 Wiki 链接检查通过，规范与新增入口的 Markdown 相对链接检查通过；`git diff --check` 通过，业务源码未改。
- 干净重建：契约检查依赖先编译 x64 主程序及 RPC 程序集。本机未安装 `global.json` 要求的 `10.0.203`；以 `10.0.301` 编译时，显式使用 nuget.org 已完成依赖恢复，但 CsWinRT 报 `Could not find the Windows SDK path in the registry`，XAML 编译亦失败。因此**清理后的完整契约检查尚未通过**，需要先修复本机 Windows SDK／Visual Studio 构建环境。未为绕过问题修改 SDK 配置或业务项目。
- 依赖恢复另报 `SQLitePCLRaw.lib.e_sqlite3 2.1.11` 的 `NU1903` 安全警告；本次未越界升级依赖。

