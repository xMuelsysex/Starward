# 明日方舟公告 Feed 上线边界

## Goal

确认明日方舟公开公告 feed 可以上线，红点和独立公告窗口保持 No-Go。

## Confirmed Facts

- `arknights_cn` 已有 `HypergryphGameCapabilityKind.LauncherFeed` 能力门控，且 `HypergryphGameRegistry` 仅为已验证的明日方舟国服启用该能力。
- 明日方舟没有 HoYoPlay `GameId` / `LauncherId`，现有 launcher UI 通过 `CurrentGameBiz` 走 Hypergryph feed，不应强行映射到 HoYoPlay。
- `GameBannerAndPost.UpdateGameNoticeAlertAsync()` 在 `CurrentGameId is null` 时隐藏 HoYo 公告按钮并返回，因此明日方舟不会进入 HoYo 红点接口。
- 2026-05-26 复查公开 `batch_proxy get_url_config + get_announcement`：`get_url_config_rsp` 仍只有 `payment_url`，`get_announcement_rsp` 仍只有公开 feed 字段，没有官方 unread / alert contract。
- `.pi/project/spec/backend/hypergryph-launcher-content.md` 已记录公告 feed、独立公告窗口和红点/未读 No-Go 边界。

## Requirements

- 可以上线的范围仅限明日方舟公开 launcher feed：banner、公告/新闻分组、单条公开 `http/https` `jump_url` 外部打开。
- 红点、未读提醒、独立公告窗口、内嵌 WebView 公告中心不随本次 feed 上线。
- 不使用 `start_ts`、`id`、`pin`、`tab_id`、`data_version` 或本地打开历史推断官方未读。
- 不调用 HoYo `GameNoticeClient.IsNoticeAlertAsync` / `getAlertAnn`，不复用 HoYo UID、HoYo 公告窗口、HoYo launcher content 路径。
- 不发送或持久化账号 token、Cookie、真实 device id、device secret、私有签名或 native bridge 状态来支持 feed。
- 上线前需确认当前工作区没有把无关本地文件纳入提交。

## Acceptance Criteria

- [x] `arknights_cn` launcher feed 能通过 `HypergryphLauncherContentService` 加载公开 banner 和公告分组。
- [x] `arknights_cn` 不显示 HoYo 公告按钮/红点，也不调用 HoYo notice alert API。
- [x] 公告 item 只打开公开 `http/https` `jump_url`；非公开 scheme 被过滤。
- [x] 公开接口失败、JSON 异常、空 feed 时 UI 可隐藏 feed，不阻断 launcher 页面。
- [x] 验证结果记录到本任务，明确红点和独立公告窗口仍为 No-Go。
- [x] 提交前排除 `.ace-tool/index.json` 删除、`nul`、`xunfang_Data/` 等无关脏改。

## Notes

- 这是轻量上线边界确认任务，PRD-only 即可；若后续发现需要代码修改，再补 `design.md` / `implement.md`。
- 相关提交：`cc90adb docs: record Arknights red dot contract`。
