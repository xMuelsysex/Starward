# Starward 桌面测试清单

日期：2026-10-28（本机 +08:00）。目标源码：`ef3020f`。执行者：浮浮酱；桌面控制：Orca Windows provider。

## 执行规则

- 每项状态：待执行 / 通过 / 失败 / 阻塞 / 暂缓；部分覆盖注明“部分阻塞”。只有观察到期望结果才标记通过。
- 当前源码临时 Debug x64，显式 SDK 10.0.301；显示版本 `1.0.0`。候选清单为证据目录 `candidate-manifest.json`，完整上下文见 `report.md`。
- 独立数据库目录为 `runtime/data/`，真实数据库保持原位。便携配置位于测试目录；固定磁盘便携模式仍共享 `%LocalAppData%/Starward` 缓存、WebView2 和日志，导航会保存测试偏好及自动读取公共资源。
- 使用窗口枚举选定窗口，再取新鲜控件树和截图；每次动作后复读状态。原始证据存放 Git 忽略的 `local-data/desktop-validation/2026-10-28/`；表中证据为该目录相对文件名。
- 安装更新、游戏启动、区服文件覆盖、真实数据写入、扫码登录保持暂缓；本轮无源码修复。

## 清单与实际结果

| ID | 前置条件 | 操作 | 期望结果 | 状态 | 证据/备注 |
| --- | --- | --- | --- | --- | --- |
| ENV-01 | Orca 运行 | 查询 capabilities 和 list-apps | Windows provider 可响应，支持观察与操作 | 通过 | provider=`orca-computer-use-windows`；后续实际执行截图、点击和 Select |
| ENV-02 | 本地项目可读 | 确认二进制来源和版本 | 存在可标识的当前源码候选 | 通过 | `candidate-manifest.json`；显式离线元数据编译成功，保持项目 SDK 锁定原样 |
| ENV-03 | 已有候选 | 启动、枚举并读取窗口 | 可见 WinUI 窗口，有控件树和截图 | 通过 | `01-startup.json`、`02-open-selector.png/json`；测试进程 PID 28064 |
| UI-01 | 主窗口可见 | 检查标题栏、主导航与文本 | 主界面可读，无错误对话框 | 通过 | `25-ark-cn-launcher.png/json`、`40-endfield-cn-launcher.png/json`；选择器布局单列 UI-02 |
| UI-02 | 1800×1014、144 DPI | 打开选择器并检查鹰角入口 | 官服/B服可访问，Global 隐藏 | 失败 | BUG-01：两张鹰角卡被裁切，UIA Offscreen；加宽后官服/B服存在且 Global 隐藏。`59-default-selector.png`、`60-overflow-measured.json`、`78-ark-menu-final.json`、`43-endfield-b-menu.json` |
| UI-03 | 加宽至2550×1400 | 切换四个鹰角 GameBiz | 游戏/区服标识及导航同步 | 通过 | `23-ark-cn`、`33-ark-b-selected`、`38-endfield-cn-selected`、`44-endfield-b-selected` 的 png/json；加宽为绕过 BUG-01 的执行条件 |
| UI-04 | 独立空库、无已安装游戏 | 观察主按钮及设置入口 | 安装/自定义启动及修复/预下载符合支持范围 | 部分阻塞 | `25/34/40/45` 启动页：前三服“安装游戏”，终末地B服“配置启动”；未出现预下载按钮。已安装态修复/预下载、定位与执行效果未覆盖 |
| UI-05 | 四服未登录 | 分别进入森空岛 | 显示登录入口与未登录说明 | 通过 | `26-ark-cn-skland`、`35-ark-b-skland`、`39-endfield-cn-module-state`、`46-endfield-b-skland` 的 png/json；未扫码 |
| UI-06 | 终末地未登录 | 查看模块及按钮启用状态 | 角色档案可用，数据依赖模块禁用 | 通过 | `74-endfield-module-enabled.json`：角色档案 true，七个数据模块及刷新数据 false；`73-endfield-final-modules.png` |
| UI-07 | 终末地B服未登录 | 启动器/森空岛往返两轮 | 未登录状态稳定，无残留忙碌或错页 | 通过 | `48-endfield-b-round1-skland` 至 `52-endfield-b-final-skland` 的 png/json |
| UI-08 | 独立空库 | 进入四服记录页，仅观察 | 空状态与在线同步入口符合范围 | 通过 | `28-ark-cn-gacha`、`41-endfield-cn-gacha`、`47-endfield-b-gacha` 显示“没有抽卡记录”；`80-ark-b-gacha-final`、`81-ark-b-gacha-settled` 隐藏更新记录并显示本地导入说明 |
| UI-09 | 主窗口可见 | 打开关于/常规/下载并返回 | 页面可读、可返回、版本可核对 | 通过 | `55-about-return` 显示1.0.0；`56-general-page`、`64-download-settings-view`、`69-endfield-b-launcher-final`；设置值保持原样 |
| UI-10 | 两种尺寸、144 DPI | 导航、滚动、检查布局 | 无入口遮挡或不可达 | 失败 | BUG-01：`61-selector-right-result.json`、`61-selector-down-result.json` 均保持 Offscreen；加宽后可访问 |
| LOG-01 | 已完成导航 | 按测试 PID 检查日志 | 公共资源加载无解析故障 | 失败 | BUG-02：终末地官方视频 `content.video` 对象按string解析失败3次；`72-asset-warning-details.txt`、`83-final-log-counts.json` |
| AUTH-01 | 主人扫码且另行确认 | 登录、刷新、离页清会话 | 真实登录与会话行为正确 | 暂缓 | 需要主人参与与真实账号授权 |
| DATA-01 | 森空岛已登录 | 八模块、筛选与详情 | 真实资料正确 | 暂缓 | AUTH-01 前置 |
| DATA-02 | 混合绑定且授权 | 比较官服/B服角色 | 渠道与绑定选择符合预期 | 暂缓 | 需要合适账号绑定 |
| WRITE-01 | 另行确认 | 安装/更新、启动、区服文件覆盖及记录写入 | 按功能合约验证 | 暂缓 | 保持真实数据及游戏文件原样 |

## 结果汇总

- 18项：10通过、3失败、1部分阻塞、4暂缓。失败对应2个独立缺陷，详见 `report.md`。
- 覆盖当前源码临时 Debug x64；完整打包、自动化测试、登录后内容与真实写入流程保持未验。
- 本轮只交付测试结果及规范/任务记录；缺陷修复等待单独授权。
