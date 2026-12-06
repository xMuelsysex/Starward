# Technical Design: Endfield Skland UI Redesign

> Historical 2026-07 design. The 2026-10-29 request to align Skland with Starward replaces the industrial card styling with shared theme cards and native adaptive navigation. Current visual authority: [Skland Page Consistency](../../../../spec/frontend/css-design.md#skland-page-consistency); implementation and verification boundary: [redesign task](../../../2026-10-29-skland-starward-ui/task.md). Authentication and data projection contracts remain in the Skland spec.

## Scope

This design covers the Endfield mode of `SklandPage` only. It adapts official mobile Skland Endfield visual language into a native Starward desktop layout.

No authentication, API, feature-gate, or data-contract changes are part of this redesign.

## Design Direction

Name: **Endfield Skland Master-detail Dashboard**

Chosen user preference update: after seeing Module 0, user asked to restore the normal Starward background and make the content layout resemble the existing MiHoYo/HoYoLAB toolbox page: a left-side master/navigation column and right-side detailed information area.

Visual principles:

- Use native Starward/MiHoYo-toolbox shell behavior: default page background, left master column, right detail content.
- Keep official Endfield visual language inside the right-side detail modules: bracket headers, light industrial cards, subtle barcode marks, thin accent lines.
- Avoid a narrow mobile-only content column; desktop width should be used for a readable two-pane layout.
- Preserve the official mobile module order within the right-side details: account header → 协议者 → 实时数据 → 光荣之路 → 地区建设 → 地区探索 → 影拓丰碑 → 帝江号.
- Keep Arknights page visually stable unless the user separately approves shared layout changes.
- Do not copy phone status bars or mobile navigation chrome; use native Starward header/actions.

## Layout Preview

```text
┌──────────────────────────── Starward page background ───────────────────────┐
│ ┌─ left master column / 母栏 ─────┐ ┌─ right detail area ─────────────────┐ │
│ │ avatar / login state             │ │ 森空岛 · 终末地      [刷新][重新登录]│ │
│ │                                  │ │                                    │ │
│ │  [角色档案]                      │ │ [角色档案]                         │ │
│ │  [协议者]                        │ │ ┌ profile card ─────────────────┐ │ │
│ │  [实时数据]                      │ │ └───────────────────────────────┘ │ │
│ │  [光荣之路]                      │ │                                    │ │
│ │  [地区建设]                      │ │ [协议者] barcode                  │ │
│ │  [地区探索]                      │ │ ┌portrait┐ ┌portrait┐ ┌portrait┐ │ │
│ │  [影拓丰碑]                      │ │                                    │ │
│ │  [帝江号]                        │ │ [实时数据]                         │ │
│ │                                  │ │ ┌体力┐ ┌活跃/每周/通行证────────┐ │ │
│ │  footer: refresh / account action│ │                                    │ │
│ └──────────────────────────────────┘ │ [光荣之路] [地区建设] ...          │ │
│                                      └────────────────────────────────────┘ │
└──────────────────────────────────────────────────────────────────────────────┘
```

Master/detail rule: the left column selects the active Endfield Skland module; the right detail pane renders only that selected module instead of stacking every module in one long page. On narrow windows, the design may collapse back to a single vertical scroll.

## Module Designs

### 0. Endfield Visual Foundation

Introduce Endfield-only page resources or local styles:

- Endfield section cards should not set a custom fill; they stay transparent so the normal Starward page background remains visible.
- `EndfieldPanelBorderBrush`: low-contrast gray border.
- Accent brushes: orange/yellow-green/cyan/violet.
- Shared section header component/style with:
  - left icon or glyph area;
  - bracket title text `[标题]`;
  - faint barcode/tech mark;
  - right action (`更多`, `全部`, `添加到桌面`) where applicable.
- Master/detail shell inspired by `GameRecordPage`: left navigation/mother column, right content frame/detail pane.

Implementation preference: XAML styles/resources and small helper view models rather than duplicating huge panels. Background should remain the normal Starward page background, and Endfield section cards should not add a separate custom background fill.

### 1. Overview + Account Header

Mobile-style adaptation:

- Replace generic top card in Endfield mode with a single full-width profile card instead of a desktop two-column hero.
- Contents: avatar/current placeholder, name, Lv., world level, server, redacted role ID, create time.
- Quick summary chips may appear as a compact row inside the same card, not as a separate desktop dashboard panel.
- Keep refresh and re-login buttons out of the Endfield profile card; actions remain available through the left mother column or existing native page commands.
- Login-empty state should reuse this shell but show QR/login instruction.

### 2. 协议者 / Character Strip

Reference-inspired top strip:

- Endfield mode shows the first/highest-priority characters as portrait cards before other data modules.
- Card shape:
  - portrait area, level overlay, bottom white name plate, orange accent baseline;
  - top-left small badges for profession/property/rarity if available;
  - fallback icon/gradient when no image URL is available.
- Full character list can remain as the existing grid below or be folded into an expandable `全部` area, depending implementation complexity.

Data source: existing `FilteredCharacters` plus `SklandCharacterView` fields.

### 3. 实时数据

Use two-card layout like the reference:

- Large resource card:
  - `体力` / value / recovery text / green status dot when full.
- Wide status card:
  - `每日活跃`, `每周事务`, `通行证`, `蚀像寻遗`, `世界等级` as rows/tiles.
  - Optional `启动游戏` action only if existing launcher interaction is already available and safe; otherwise omit for MVP UI redesign.

### 4. 光荣之路 + 地区建设

光荣之路:

- Horizontal wide card with large total count, category counts, pale hex/medal placeholders.
- Use current achievement count and medal records; no new API.

地区建设:

- One-column stacked cards by default to preserve official mobile rhythm.
- On wider windows, allow two columns only when the reference already shows paired cards (地区建设, 帝江号 rooms).
- Card contains domain/settlement name, domain level, up to 3 child settlement rows, locked row state when missing.
- Color wash at bottom follows domain accent.

### 5. 地区探索 + 影拓丰碑 + 帝江号

地区探索:

- Table-like module with columns matching screenshot concepts: area, puzzle, treasure chest, equipment chest, piece, blackbox.
- Use compact `count/total` display and dash for unknown values.

影拓丰碑:

- Feature card: left image placeholder or dark illustration panel, right two-column medal/objective list.
- If no image asset is available, use geometric placeholder rather than fetching extra assets.

帝江号:

- Responsive room-card grid.
- Room card: icon/color, room name, `Lv.`, small progress bars, assigned avatar slots or empty/locked slots.
- Use existing room data only.

## Data / View Model Impact

Likely additions are UI-facing only:

- Optional Endfield-specific view models in `SklandService.cs` or a new local file under `Features/Skland`:
  - `EndfieldSectionHeaderView` if needed.
  - `EndfieldDomainCardView`.
  - `EndfieldRegionProgressView`.
  - `EndfieldRoomCardView`.
- Avoid forcing these structures into Core API models.
- Keep `SklandLoginResult` as the page-state source unless implementation becomes too tangled.

## Approval Gate

Implementation must stop at each module boundary:

1. Present the module's intended XAML/data changes to the user.
2. Wait for explicit approval (`确认/继续/可以/是`).
3. Implement only that module.
4. Build/check relevant scope.
5. Present result summary before moving to the next module.

## Compatibility

- Arknights mode should keep current section order and labels unless the user approves shared style extraction.
- Endfield Global remains unsupported for Skland.
- Existing scan login and refresh flows remain unchanged.

## Validation Strategy

Before final completion:

- Contract tests: `dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore`.
- Build: `pwsh -NoProfile -ExecutionPolicy Bypass -File "./build.ps1"`.
- Manual visual smoke:
  - Endfield CN/Bilibili page displays the redesigned modules.
  - Arknights page still loads and retains expected sections.
  - Empty/login/error states remain readable.
  - Narrow and wide window sizes do not cause horizontal overflow.
