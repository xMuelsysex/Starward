# Redesign Endfield Skland UI from references

## Goal

Redesign the Endfield 森空岛 page UI so it visually follows the provided official mobile Skland Endfield screenshots while remaining a native Starward WinUI desktop page.

## User Value

- Endfield players see a 森空岛 profile page that feels closer to the official Endfield Skland visual language.
- The page highlights the same high-value modules visible in the reference screenshots: 我的协议者/干员、实时数据、光荣之路、地区建设、地区探索、影拓丰碑、帝江号.
- UI implementation is controlled: each visual module must be reviewed and approved by the user before code changes for that module start.

## Reference Images

- `C:/Users/Muelsyse/Documents/Tencent Files/2205286817/nt_qq/nt_data/Pic/2026-06/Thumb/5265e8e375329b080230c26d4e1073d5_720.jpg`
- `C:/Users/Muelsyse/Documents/Tencent Files/2205286817/nt_qq/nt_data/Pic/2026-06/Thumb/afc3e9e7fe37a2c9ea15615e854a4933_720.jpg`

## Confirmed Visual Facts from References

- Overall style is light gray, layered, industrial UI with subtle paper/noise texture and low-contrast panels inside the content cards; the full page background should remain Starward's normal background after user feedback.
- Section headers use strong black icons, bracketed Chinese titles such as `[干员]`, `[实时数据]`, `[光荣之路]`, `[地区建设]`, `[地区探索]`, `[影拓丰碑]`, `[帝江号]`, plus faint barcode/tech marks.
- Primary accents are narrow neon/yellow/cyan/orange lines, not large saturated backgrounds.
- Character cards are tall portrait tiles with cropped artwork, bottom white name plate, level overlay, and small square status/type badges.
- Realtime data uses one large resource card plus one wide multi-row status card.
- 光荣之路 uses a large horizontal card with total count and medal/category counts plus pale geometric medal placeholders.
- 地区建设 uses paired cards with title, Lv., child node rows, and subtle tinted bottoms.
- 地区探索 is table-like: area image/name at left, several progress columns with compact count/total values.
- 影拓丰碑 is a horizontal feature card with a large boss/monument image left and a two-column list of medals/objectives right.
- 帝江号 is a responsive room-card grid with colored room icon, Lv., progress bars, and assigned character avatars/empty slots.

## Repository Facts

- Current page: `src/Starward/Features/Skland/SklandPage.xaml` is a generic card/ItemsControl layout shared by Arknights and Endfield.
- Current state/model source: `src/Starward/Features/Skland/SklandPage.xaml.cs` exposes section titles, stat collections, game-data sections, and filtered characters.
- Current data mapping: `src/Starward/Features/Skland/SklandService.cs` already maps Endfield data into sections and characters.
- This task should not alter Skland login, signing, credential handling, feature exposure, or API contracts.

## Requirements

- Redesign Endfield mode only unless a shared style change is explicitly approved.
- Keep Arknights 森空岛 page behavior visually stable unless a shared component change is unavoidable and reviewed.
- Preserve existing Skland login/refresh/authentication behavior.
- Build the design as module-by-module changes, each requiring user review before implementation:
  1. Endfield visual foundation / design tokens.
  2. Overview + account header.
  3. Character / 协议者 strip and full list treatment.
  4. Realtime data cards.
  5. 光荣之路 + 地区建设 cards.
  6. 地区探索 table + 影拓丰碑 feature card + 帝江号 room grid.
- Before any code edit for a module, present a preview/spec for that module and wait for explicit user approval.
- Desktop layout should use a Starward/MiHoYo-toolbox-like master/detail structure: left mother column for module navigation/account actions, right detail pane for Endfield official-style cards. Do not copy phone status bars or mobile nav chrome.
- Maintain readable contrast and WinUI accessibility: text remains legible on light gray surfaces, icon-only actions need labels/tooltips, focus/keyboard behavior remains intact.

## Out of Scope

- New Skland API endpoints, sign-in, gacha history, Global support, or persistent Skland credentials.
- Rich official image assets not already returned by APIs unless separately approved.
- Replacing Starward's whole navigation shell with mobile app chrome.
- Implementing before the user approves the proposed design.

## Acceptance Criteria

- [x] Trellis subtask exists and is linked to the Endfield Skland parent task.
- [x] User reviews and approves the overall Endfield Skland UI direction before implementation begins.
- [x] Each module is reviewed by the user before its code changes are made.
- [x] Final Endfield UI includes reference-inspired treatments for: 协议者/干员, 实时数据, 光荣之路, 地区建设, 地区探索, 影拓丰碑, 帝江号.
- [x] Arknights 森空岛 mode remains functional and is not unintentionally restyled.
- [x] Validation includes at least contract tests and `build.ps1` after implementation.

## Open Questions

None blocking. User first selected the “更像官方手机端” direction on 2026-06-06, then refined Module 0 after visual review: restore the default Starward background and use a MiHoYo/HoYoLAB-style left mother column plus right detail area while keeping Endfield official card/module visuals.
