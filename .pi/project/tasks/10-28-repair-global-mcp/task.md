# 全局 MCP 故障修复

## 目标与决策

主人授权修复 ace-memory、codegraph、fast-context；随后明确确认全局及凭据配置修改。范围为 `C:/Users/Muelsyse/.pi/agent/mcp.json`，保持 Starward 业务代码和账号数据原样。凭据值不写入记录。依照当前要求，不运行测试。

## 计划

- 读取实际配置和 Pi 1.4.0 解析实现，定位后最小修改。
- 定位 codegraph 连接关闭原因，证据不足时保留原配置。
- 远端故障保留真实错误，不通过禁用服务掩盖。

## 验证记录

- `dist/extensions/mcp/runtime.js` 的 `createDefaultTransport` 对 env 调用 `resolveConfigValueOrThrow`。
- `dist/core/resolve-config-value.js` 的 `parseConfigValueTemplate` 将 `$NAME` 解析为变量；`$$` 还原字面 `$`。
- fast-context 凭据中的分隔符 `$` 后跟 JWT，导致首段被当作环境变量。仅将这个分隔符改为 `$$`；JSON 读回成功，移除转义后与原凭据相同。
- 对 ace-memory 已配置 URL 读取公开响应，收到 Cloudflare Tunnel error 1033，表明远端隧道不可用；未发送配置中的授权头，未修改 URL 或凭据。
- 主会话 bash/bash_bg 多次返回 `(no output yet)`；Playwright 执行通道报 browser already in use，未关闭占用浏览器。
- npm 日志 `C:/Users/Muelsyse/AppData/Local/npm-cache/_logs/2026-10-28T08_46_08_049Z-debug-0.log` 记录缓存 `_npx/b35c7bbe985a963d/package.json` 缺失，退出码 -4058。主会话亲自读取日志，并核对 npm `libnpmexec/lib/index.js` 的 `PackageJson.load(installDir)` 调用。
- codegraph 的 npx 参数前新增 `--cache C:/Users/Muelsyse/.pi/agent/cache/codegraph-npm`，下次启动使用独立新缓存安装相同 1.6.0 版本。保留残缺缓存，未修改环境或工具列表。JSON 读回确认参数与其他服务保持预期。
- 未运行测试；尚未重载会话、下载新缓存或验证 MCP 连接。

## 结论

fast-context 配置转义已修复；codegraph 已改用独立新缓存路径，等待下次启动实际安装与连接。ace-memory 需远端维护方恢复隧道，现有配置保持原样。需执行 `/reload` 生效；当前结果仅为配置修复与静态读回，连接恢复尚未确认。
