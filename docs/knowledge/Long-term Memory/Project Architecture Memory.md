# Project Architecture Memory

## Product identity

- Starward is a Windows desktop third-party launcher originally focused on replacing HoYoPlay / miHoYo Launcher for HoYoverse PC games.
- User-facing feature families visible from README/history: launcher, playtime, account switching, screenshots, gacha records, game records, settings, update/install flows, localization.
- From 2026 Trellis work onward, Starward expanded toward non-HoYoPlay providers, especially Hypergryph / Arknights / Endfield.

## Repository shape

- `src/Starward` — WinUI 3 desktop app, pages, feature services, app configuration, navigation, local UI orchestration.
- `src/Starward.Core` — provider clients, API models, domain models, JSON contexts, package metadata contracts.
- `src/Starward.RPC` — named-pipe gRPC sidecar for privileged/install/package operations.
- `src/Starward.ContractTests` — executable contract checks for cross-layer invariants that are hard to cover with normal unit tests.
- `src/Starward.Language` — localization resources.
- `.pi/project/spec` — executable implementation contracts and project-specific guidance.
- `docs/knowledge` — project knowledge vault, created 2026-06-04.

## Core architecture lessons

- Feature work usually crosses UI, service, Core API, persistence/config, and contract-test layers; do not change only the visible page if a central registry or service owns the rule.
- Starward has accumulated intentional compatibility behavior. Avoid deleting identities/settings just because a feature is hidden from UI.
- Capability gates are first-class architecture. Source-of-truth gate examples:
  - `GameFeatureConfig.SupportedPages` for navigation/page availability.
  - `HypergryphGameRegistry` for Hypergryph package/feed/background/repair/predownload/etc.
  - HoYoPlay `GameId` / `LauncherId` mapping for HoYo-only integrations.
- Contract tests often inspect source patterns to protect architecture. Update them to express new invariants whenever changing capability or security boundaries.

## Historical anchors

- 2023-05-05 visible history starts with `aed062e Initial commit`, `a925847 create solution`, `5228b97 finish core api`, `4927539 finish launcher page`.
- 2023 history rapidly adds screenshot, gacha/warp records, launcher project, welcome page, game records, localization/update/package work.
- 2026-04 Trellis tasks introduce project-specific spec discipline and prepare Arknights/Hypergryph integration.
- 2026-05/06 commits and tasks extend Starward from HoYoPlay-only assumptions to explicit multi-provider capability boundaries.

## Implementation rule

When adding a new provider feature, first answer:

1. What is the persisted identity (`GameBiz`)?
2. Is there a HoYoPlay `GameId`, or is it intentionally null?
3. Which registry/gate owns the capability?
4. Which service owns API/persistence behavior?
5. Which contract test prevents accidental cross-provider leakage?
