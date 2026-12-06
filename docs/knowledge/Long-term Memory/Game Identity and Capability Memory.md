# Game Identity and Capability Memory

## Core invariant

- `GameBiz` is the persisted cross-feature game/server identity.
- HoYoPlay `GameId` / `LauncherId` are provider-specific identities and must remain null for non-HoYoPlay games.
- A game can be `IsKnown()` for compatibility while hidden from selector or unsupported for a capability.

## Source-of-truth files

- `src/Starward.Core/GameBiz.cs`
- `src/Starward.Core/HoYoPlay/GameId.cs`
- `src/Starward.Core/HoYoPlay/LauncherId.cs`
- `src/Starward.Core/Hypergryph/HypergryphGameRegistry.cs`
- `src/Starward/Features/GameFeatureConfig.cs`
- `src/Starward/Features/GameSelector/GameSelector.xaml.cs`
- `src/Starward.ContractTests/Program.cs`

## Provider identity rules

- HoYoPlay games can map to canonical `GameId` and `LauncherId`.
- Hypergryph games must not map to HoYoPlay `GameId` or `LauncherId`.
- Fake `GameId` objects carrying Hypergryph `GameBiz` must be rejected/normalized to null.
- `PageBase` and main navigation normalize HoYoPlay `GameId` before exposing it; feature pages should use `CurrentGameBiz` for provider-independent identity.

## Visibility vs compatibility

- `AllGameBizs` is a built-in selectable list, not the total compatibility universe.
- `IsKnown()` can remain true when a game/server is hidden.
- `GameSelector.IsSelectableGameBiz` and auto-search candidates can hide compatibility-only entries.
- As of 2026-07-16:
  - `arknights_global` remains known but hidden.
  - `endfield_global` remains compatibility/presentation-only in several flows and hidden from selector/auto-search.
- Hidden Global identities are excluded from `AllGameBizs`, `GameSelector.IsSelectableGameBiz`, language-family defaults, saved pinned restoration, and `HypergryphAutoSearchCandidates`.
- `arknights_bilibili` remains a selectable built-in identity.

## Capability rules

- Do not infer package install/update/repair/predownload from presentation/feed/news/official-site evidence.
- Do not infer Bilibili/global support from official/CN support without explicit endpoint/registry proof.
- Do not let a fallback path accidentally enable a capability; failure should be explicit when contract proof is missing.

## Validation memory

Use contract tests for:

- known game identity matrix;
- HoYoPlay identity isolation;
- `GameFeatureConfig` page set per `GameBiz`;
- selector hidden entries and auto-search candidates;
- package capability adapters;
- RPC rejection of unsupported/forged package operations.

## Gotcha

A selector-hidden server can reappear through multiple paths:

1. `GameBiz.AllGameBizs`;
2. language-dependent default game-family entry;
3. server suffix loop (`_cn`, `_global`, `_bilibili`);
4. saved pinned selections;
5. auto-search candidates.

Search all five before reporting a server hidden.
