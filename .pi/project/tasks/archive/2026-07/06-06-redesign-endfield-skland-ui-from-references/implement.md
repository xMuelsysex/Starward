# Implementation Plan: Endfield Skland UI Redesign

## Preconditions

- User has reviewed and approved `design.md` overall direction: Endfield official card visuals inside a Starward/MiHoYo-style master/detail shell.
- User understands that implementation is gated per module and must approve each module before code edits for that module.
- Existing uncommitted non-UI fix work should be handled deliberately before large UI edits to avoid mixed commits.

## Module-by-Module Checklist

### Module 0 — Visual Foundation

- [x] Ask user to approve foundation tokens/header style preview.
- [x] Add Endfield-only XAML styles/resources for card panels, accent lines, section header, and master/detail shell foundations; keep the full page background as the default Starward background.
- [x] Keep Arknights visual path unchanged.
- [x] Quick compile check if XAML binding/resources changed.
- [x] Present diff summary and wait before Module 1.

### Module 1 — Overview + Account Header

- [x] Ask user to approve overview/header layout preview.
- [x] Add Endfield-specific header shell while preserving login/refresh commands outside the profile card.
- [x] Ensure empty/login/error states remain readable.
- [x] Validate page compiles.
- [x] Present result and wait before Module 2.

### Module 2 — 协议者 Character Strip

- [x] Ask user to approve character card design.
- [x] Add Endfield portrait-card strip/grid treatment.
- [x] Preserve filters/search/sort behavior.
- [x] Use fallbacks for missing character images.
- [x] Validate page compiles.
- [x] Present result and wait before Module 3.

### Module 3 — 实时数据

- [x] Ask user to approve realtime layout.
- [x] Replace Endfield realtime stat rendering with resource card + wide multi-row status card.
- [x] Do not add launcher action unless separately approved and existing safe command path is identified.
- [x] Validate page compiles.
- [x] Present result and wait before Module 4.

### Module 4 — 光荣之路 + 地区建设

- [x] User approved continuing from Module 3 into the remaining modules in one batch for unified review.
- [x] Map existing achievement/domain/settlement data into reference-style cards.
- [x] Keep null/unknown data fallbacks visible.
- [x] Validate page compiles.
- [x] Include result in unified review before final acceptance.

### Module 5 — 地区探索 + 影拓丰碑 + 帝江号

- [x] User approved continuing from Module 4 into Module 5 in one batch for unified review.
- [x] Add region-progress table.
- [x] Add Shadow Monument feature card.
- [x] Add Dijiang room-card grid.
- [x] Validate page compiles.
- [x] Present result as part of final unified review.

### Final Validation

- [x] Run contract tests:
  ```bash
  dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore
  ```
- [x] Run project build with repository script:
  ```bash
  pwsh -NoProfile -ExecutionPolicy Bypass -File "./build.ps1" -Output "build/Starward-ui-review-9"
  ```
- [x] Review diff for accidental auth/API/Global-support changes.
- [x] Manual smoke checklist:
  - Endfield CN/Bilibili Skland page renders redesigned modules.
  - Arknights Skland page still works.
  - Login, refresh, error, empty states remain clear.
  - No raw credential/sign/token logging or persistence added.

## Risky Files

- `src/Starward/Features/Skland/SklandPage.xaml`: highest visual/layout risk; avoid one huge unreviewed rewrite.
- `src/Starward/Features/Skland/SklandPage.xaml.cs`: keep UI state and commands stable.
- `src/Starward/Features/Skland/SklandService.cs`: only add UI projection helpers if needed; do not change API/auth flow.
- `src/Starward.ContractTests/Program.cs`: update only if UI contract expectations need durable guards.

## Rollback Plan

- Because changes are module-gated, rollback should revert only the latest module's XAML/view-model changes.
- If page becomes unstable, keep Endfield feature enabled but temporarily fall back to existing generic `SklandPage` layout while preserving fixed Skland data models.

## Out-of-Scope Guard

Do not include:

- Endfield sign-in/attendance.
- Endfield gacha UI inside Skland page.
- Endfield Global Skland exposure.
- Persistent Skland credentials.
- Duplicate signing/authentication implementation.
- Mobile phone status bar or full mobile app shell clone.
