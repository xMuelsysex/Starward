# 明日方舟 SelfQuery contract 研究

## Goal

研究 Arknights 是否存在可接入的自助查询 contract，并保持与 HoYo SelfQuery 隔离。

## Parent Task

- Parent: `05-20-arknights-hoyo-platform-differences`
- Priority: P3

## Requirements

- 确认官方是否有等价 self-query 数据源。
- 不复用 HoYo SelfQueryPage 查询类型和数据表。
- 若可行，设计独立 provider/model。

## Acceptance Criteria

- [x] 研究结论明确是否创建实现任务。
- [x] 无 contract 时保持页面关闭。

## Out of Scope

- 把 HoYo 查询入口暴露给 Arknights。

## Research Result - 2026-05-26

- 结论：No-Go。未找到可安全接入的 Hypergryph/Arknights 官方自助查询 API 或页面 contract；不创建实现任务。
- 保持 `GameFeatureConfig.arknights_cn.SupportedPages` 不包含 `SelfQueryPage`；现有导航会继续隐藏并拦截该页面。
- 不复用 HoYo `SelfQueryPage`、`SelfQueryService`、`SelfQueryClient`、Genshin/StarRail/ZZZ query types、HoYo self-help URL auth query、Mihoyo/Hoyoverse public-operation endpoints、HoYo Cookie 或账号查询表。
- 当前 Account Center 已验证 API 只覆盖 `role/info`、`inquiry/diamond`、`inquiry/gacha/cate`、`inquiry/gacha/history`；这些不能推导为 Arknights self-query contract。
