# 2023-2025 Project Evolution Notes

## Scope

This note summarizes the visible git history before the Trellis/Hypergryph wave. Use [[../Sources/Commit Index|Commit Index]] for the exhaustive commit list.

## 2023 visible beginning

- Earliest visible commit: `aed062e Initial commit` on 2023-05-05.
- Early commits created the solution, core API, launcher page, account-name verification, banner hiding, config defaults, layout fixes, screenshot page, and gacha/warp records.
- The app was already a WinUI/.NET desktop launcher with Core clients and UI pages, not a web/electron app.

## Core product direction

From README and early commits, Starward's initial product shape was:

- third-party HoYoPlay replacement;
- Windows desktop app;
- launcher basics plus personal utility features;
- game time, account switching, screenshots, gacha records;
- localization and packaging as long-running concerns.

## Architecture learning

- Core/provider clients and UI feature pages were separated early.
- Launcher and gacha features grew together with persistent configuration and local cache behavior.
- The app accumulated many compatibility paths before Hypergryph work; later provider extensions must respect these old assumptions.

## Important early themes from commit subjects

- Gacha/warp record implementation and refactoring.
- Screenshot viewing/capture.
- Launcher project and update/package support.
- Config defaults, cache folders, removable storage, crash logs.
- Localization and release packaging.

## Study takeaway

The project started as a practical HoYoPlay replacement and evolved feature-by-feature. Later AI/Trellis work should not impose a new architecture from scratch; it should identify the existing owner for each concern and extend it with minimal provider-neutral abstractions.

## How to study old commits

- Use `docs/knowledge/Sources/Commit Index.md` for chronological lookup.
- For a specific feature, filter by area/subject rather than reading all commits.
- Treat older commit subjects as clues; inspect actual files before relying on exact behavior.
