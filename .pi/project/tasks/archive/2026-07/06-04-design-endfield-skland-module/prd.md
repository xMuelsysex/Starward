# Design Endfield Skland module

## Goal

Design a Starward 森空岛 module experience for Arknights: Endfield that is comparable in value to the existing Arknights 森空岛 page while fitting Endfield's available Skland APIs and Starward's current feature architecture.

## User Value

- Endfield players can use the same Starward navigation pattern to scan-login with 森空岛 and inspect account data without leaving Starward.
- The module should reuse the existing trusted Skland login/signing path instead of introducing a second authentication implementation.
- The design should identify MVP scope and later expansion points before implementation begins.

## Confirmed Repository Facts

- `src/Starward/Features/Skland/SklandPage.xaml` and `SklandPage.xaml.cs` currently render an Arknights-oriented page: overview, collection stats, realtime stats, building stats, game data sections, and an operator grid with profession/rarity/search/sort filters.
- `src/Starward/Features/Skland/SklandService.cs` currently supports `GameBiz.arknights_cn` and `GameBiz.arknights_bilibili` only. It chooses `appCode == "arknights"` bindings and channel master IDs `1` / `2`.
- `src/Starward.Core/Skland/SklandClient.cs` already implements scan login, OAuth token to grant code, cred generation, binding fetch, signed GET requests, player info, and cards.
- `GameFeatureConfig` currently exposes `SklandPage` only for Arknights CN/Bilibili. Endfield CN/Global/Bilibili expose launcher/settings/screenshot/gacha pages but not Skland.
- Contract tests currently assert Endfield feature pages do not include `SklandPage`; implementation will need intentional test updates if Endfield Skland is enabled.

## Confirmed External API Facts

- `FrostN0v0/nonebot-plugin-skland` provides reusable Endfield Skland endpoints:
  - Endfield card detail: `GET https://zonai.skland.com/web/v1/game/endfield/card/detail?roleId={roleId}&serverId={serverId}&userId={userId}`; response under `data.detail`.
  - Endfield attendance: `POST https://zonai.skland.com/web/v1/game/endfield/attendance` with signed Skland headers and `sk-game-role: 3_{roleId}_{serverId}`.
  - Endfield gacha history: `GET https://ef-webview.hypergryph.com/api/record/char|weapon?token={role_token}&server_id={serverId}&lang=zh-cn...`.
  - Endfield gacha content: `GET https://ef-webview.hypergryph.com/api/content?pool_id={poolId}&server_id={serverId}&lang=zh-cn`.
- Endfield binding data can be discovered from `/api/v1/game/player/binding` by selecting `appCode == "endfield"`; binding roles include `roleId` and `serverId`.
- Gacha APIs require a web grant token (`appCode = be36d44aa36bfb5b`, `type = 1`) and role token, unlike card/sign APIs which use the existing Skland signed cred request pattern.
- `gxy12345/arknights-plugin` mainly covers Arknights Skland APIs; it is useful as secondary auth reference but not the primary Endfield interface source.

## Product Decisions

- MVP scope: account/card detail only. Include scan login, Endfield binding selection, overview, realtime/progression sections, and character list. Exclude sign-in and gacha history from the first implementation.
- Initial server scope: expose Endfield Skland only for `endfield_cn` and `endfield_bilibili`; keep `endfield_global` unsupported until Global API/account behavior is verified.

## Proposed Requirements

- Reuse the existing Starward `SklandPage` navigation entry for Endfield-supported game biz values, with game-specific content rather than a fully separate page unless implementation complexity requires splitting internal components.
- Reuse existing scan login and Skland credential signing implementation; do not introduce a duplicate Skland auth/signature path.
- Add Endfield binding selection using `appCode == "endfield"` and role metadata instead of Arknights channel-only UID selection.
- Present Endfield account overview from card detail data: name, role ID/UID, level, world level, server, registration/create time, last login/save time when available.
- Present Endfield realtime/progression data from card detail data: stamina/dungeon, daily mission, weekly mission, battle pass, domain/settlement, spaceship/rooms, collection/achievement counts where available.
- Present Endfield character list from card detail data with search/filter/sort adjusted for Endfield concepts: rarity, profession, property/element, level/evolve phase/potential, weapon and equipped items.
- Do not expose Endfield Skland for Global in MVP.
- Keep credentials session-scoped consistent with the current Arknights Skland page unless a separate persistence requirement is explicitly added later.

## Out of Scope for MVP

- Endfield daily sign-in button and result display.
- Endfield gacha history import/rendering inside Skland page; Starward already has a separate `GachaLogPage`, so this may belong there instead of the Skland account page.
- Local cache or long-term storage of Skland credentials.
- Rich image rendering matching nonebot card output.
- Global server support unless confirmed by real Endfield Skland API behavior.

## Acceptance Criteria

- [x] Planning identifies whether MVP includes only Endfield account/card detail or also sign-in and/or gacha history.
- [x] Planning specifies how `SklandPage` behaves for Arknights vs Endfield without duplicating authentication/signing logic.
- [x] Planning specifies required Core API methods, response models, and JSON source-generation updates.
- [x] Planning specifies Endfield binding selection and failure messages for accounts without Endfield binding.
- [x] Planning specifies feature config and contract-test changes needed to expose `SklandPage` for selected Endfield game biz values.
- [x] Planning includes validation strategy for compile, contract tests, and at least one API/model smoke path using mocked JSON where practical.

## Open Product Questions

None blocking current design.

## Notes

- Design and implementation completed through `31bc40f`, `7a4660f`, and child task commit `939ab04`.
- The shared Skland authentication/signing path remains authoritative; Endfield Global, sign-in, gacha history, and credential persistence remain outside this module scope.
