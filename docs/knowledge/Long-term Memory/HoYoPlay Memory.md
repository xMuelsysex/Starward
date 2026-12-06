# HoYoPlay Memory

## Role in Starward

- HoYoPlay / miHoYo Launcher was Starward's original provider target.
- Main feature families include launch/install/update, game records, gacha records, account switching, screenshots, settings, notices, cloud/hardlink support where verified.

## Identity model

- HoYoPlay games have canonical `GameId` and `LauncherId` mappings.
- `GameId.NormalizeHoYoPlayGameId(...)` is the shared guard for suspicious/fake HoYoPlay IDs.
- `LauncherId.FromGameId(...)` should only accept supported HoYoPlay identities.
- Do not reuse HoYoPlay identity helpers for Hypergryph games except to explicitly prove they return null.

## Feature boundaries

- `GameFeatureConfig.FromGameId(...)` is appropriate when the caller owns a verified HoYoPlay `GameId`.
- `GameFeatureConfig.FromGameBiz(...)` is safer for navigation and provider-independent page gating.
- HoYoPlay services must not be called with fake Hypergryph `GameId` values.

## Historical learning

- Early project history (2023) built core launcher, screenshot, gacha/warp records, game records, update/package and localization systems around HoYoPlay assumptions.
- 2026 Hypergryph work repeatedly required separating those assumptions from durable Starward abstractions.
- The key design move was not to replace HoYoPlay concepts, but to isolate them and introduce provider capability gates.

## Gotchas

- `CurrentGameId` can be null for non-HoYoPlay games even when `CurrentGameBiz` is valid.
- UI code that assumes `CurrentGameId!` is valid will break Hypergryph pages.
- HoYo-only features should remain protected by both page visibility and local feature guards.

## Future work rule

When adding a HoYoPlay feature, verify whether it truly belongs to HoYoPlay identity (`GameId` / `LauncherId`) or should be elevated to a provider-neutral `GameBiz` capability. If it might later support Hypergryph, design the gate at `GameBiz` level first.
