# 2026-04 Trellis and Arknights Foundation Notes

## Scope

Covers Trellis task history from `.pi/project/tasks/archive/2026-04/` and journal sessions 1-8.

## Trellis foundation

Key tasks:

- `.pi/project/tasks/archive/2026-04/00-bootstrap-guidelines/`
- `.pi/project/tasks/archive/2026-04/04-28-migrate-to-0.5.0-beta.14/`
- `.pi/project/tasks/archive/2026-04/04-28-clean-legacy-trellis-template-specs/`

Lessons:

- Starward needed project-specific specs because generic Electron/React guidance was actively misleading.
- The active stack is WinUI 3 + C#/.NET + SQLite/Dapper + RPC sidecar, not a web stack.
- Trellis workflow became the planning/verification backbone: PRD/design/implement artifacts, spec updates, journal entries, and archive discipline.

## Arknights foundation

Key tasks:

- `.pi/project/tasks/archive/2026-04/04-29-04-29-add-arknights-series-game-support/`
- `.pi/project/tasks/archive/2026-04/04-29-04-29-arknights-backend-game-identity/`
- `.pi/project/tasks/archive/2026-04/04-29-04-29-arknights-research/`
- `.pi/project/tasks/archive/2026-04/04-29-04-29-arknights-launcher-flows/`
- `.pi/project/tasks/archive/2026-04/04-29-04-29-arknights-ui-selector/`

Lessons:

- Arknights forced the first major provider split: it needed `GameBiz` identity without HoYoPlay `GameId`.
- Launcher research came before implementation because official package/install evidence matters.
- UI selector exposure required backend identity, launcher flow, and page/navigation logic to align.
- Parent/child tasks were useful because research, backend identity, launcher flows, and UI selector were independently verifiable.

## Durable design decision

The most important 2026-04 decision: **do not fake HoYoPlay identities for Arknights**.

Instead:

- keep `GameBiz` as persistent game/server identity;
- allow `GameId?` to be null;
- gate features by capability;
- update UI and services to handle non-HoYoPlay games explicitly.

## Study takeaway

The Arknights integration started correctly because it was framed as a provider architecture problem, not just “add one more game to the list.” Future providers should follow the same pattern.
