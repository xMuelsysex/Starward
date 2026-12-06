# Implementation Plan: Multi-channel Hypergryph gacha records

## Scope

Implement the user's follow-up goal: extend the existing Arknights Account Center gacha-record work toward other Arknights servers and Endfield, without weakening the verified-provider boundary from earlier Trellis tasks.

## Constraints

- Do not copy `arknights_cn` Account Center endpoints to another server or game unless current official evidence proves the same contract.
- Keep `x-account-token`, `x-role-token`, Cookie, and WebView request headers transient.
- Add a `GameBiz` dimension before exposing more than one Hypergryph game/server to the shared gacha-record table.
- Keep import/export/statistics based on official fields plus derived projections; do not persist derived `GachaType`, `GachaPoolId`, `RankType`, or `Time`.

## Steps

1. Verify current official endpoint evidence for Arknights non-CN and Endfield.
2. Add per-`GameBiz` storage/query boundaries for Hypergryph gacha records.
3. Replace hard-coded `arknights_cn` gacha UI/service gates with explicit supported-game checks.
4. Enable only proven sync paths; keep unproven online sync hidden or blocked with controlled errors.
5. Preserve JSON import/export and local statistics for the supported Hypergryph gacha games that share the record model.
6. Run focused static checks, token-safety search, migration review, and a Windows build.

## Validation

- `rg` checks confirm no token values are logged or persisted.
- Database migration creates or upgrades `ArknightsGachaRecord` with `GameBiz`.
- UI gates do not expose HoYo WebCache/CloudGame paths for Hypergryph gacha games.
- Build: `dotnet build src/Starward/Starward.csproj -p:Platform=x64`.
