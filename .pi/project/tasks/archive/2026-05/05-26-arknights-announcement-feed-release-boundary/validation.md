# 明日方舟公告 Feed 上线边界 - Validation

## Result

可以上线，但上线范围限定为明日方舟公开 launcher feed：

- banner 展示
- 公告/新闻分组展示
- 单条公开 `http` / `https` `jump_url` 外部打开

红点、未读提醒、独立公告窗口、内嵌 WebView 公告中心仍保持 No-Go。

## Evidence

- `HypergryphGameRegistry` 中 `arknights_cn` 已启用 `HypergryphGameCapabilityKind.LauncherFeed`，其他未验证 Hypergryph 游戏不自动启用该能力。
- `GameBannerAndPost` 在 `CurrentGameId is null` 时走 `HypergryphLauncherContentService` 加载 feed。
- `GameBannerAndPost.UpdateGameNoticeAlertAsync()` 在 `CurrentGameId is null` 时隐藏 HoYo 公告按钮并返回，不进入 HoYo notice alert API。
- `HypergryphLauncherContentService` 只接受公开 `http` / `https` 链接，非公开 scheme 不会作为可打开链接传入 UI。
- 公开 `batch_proxy get_url_config + get_announcement` 复查结果仍没有 unread / alert contract：
  - `get_url_config_rsp` 只有 `payment_url`
  - `get_announcement_rsp` 只有公开 feed 字段：`content`、`jump_url`、`start_ts`、`id`、`need_token`、`pin`、`tab_id`

## Build

Command:

```powershell
./build.ps1
```

Result:

- Passed
- `0` warnings
- `0` errors

## Release Notes

- Release-ready scope: public Arknights launcher feed only.
- Deferred scope: red dot / unread reminder / independent announcement window.
- Current unrelated working-tree changes must not be included in any release commit:
  - `.ace-tool/index.json` deletion
  - `.gitignore` modification
  - `nul`
  - `xunfang_Data/`
