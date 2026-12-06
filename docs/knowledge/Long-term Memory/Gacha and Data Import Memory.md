# Gacha and Data Import Memory

## Historical arc

- Early visible history includes gacha/warp record pages and clients for HoYoverse games.
- 2026-05 added Arknights gacha support and then iterated through avatars, Account Center record model, Xiaoheihe import, pity rules, PRTS rule differences, and provider-by-game generalization.
- 2026-06 added Endfield gacha support under the Hypergryph/Arknights gacha family.

## Source-of-truth files

- `src/Starward.Core/Gacha/**`
- `src/Starward.Core/Gacha/Arknights/**`
- `src/Starward/Features/Gacha/**`
- `src/Starward/Features/Database/DatabaseService.cs`
- `.pi/project/spec/backend/arknights-gacha-account-center.md`
- `.pi/project/spec/backend/database.md`

## Durable rules

- Gacha records are durable user data; schema/meaning changes require migration and semantic review.
- Credentials used to fetch gacha records are transient. Persist records and stable IDs, not auth tokens/cookies.
- Import normalization must preserve source semantics and not silently coerce unknown pools/categories into wrong pity rules.
- `GameBiz` must be preserved in records and exports when supporting multiple providers/games.
- Endfield and Arknights can share service/model infrastructure only when the active `GameBiz` remains explicit.

## Arknights lessons

- Account Center role info gives UID/nickname/channel but not full role training data.
- Arknights gacha evolved from initial online sync to richer record model and import paths.
- PRTS rule differences and pity scope require explicit tests/notes; do not infer all pools share one rule.
- Operator avatars/assets are public-display resources, separate from gacha credential contracts.

## Endfield lessons

- Endfield gacha API work reused Arknights gacha infrastructure but added Endfield-specific API requests/auth/models/types.
- Export/import models needed adjustment for provider/game identity.
- UI pages must route manual sync guards by active `GameBiz`, not a hard-coded Arknights assumption.

## Validation memory

- Run contract tests for capability and persistence boundaries when changing gacha flows.
- Run database migration checks if record schema changes.
- Search for credential leakage terms before release:
  - token
  - cookie
  - credential
  - role token
  - account token

## Future work rule

If adding another provider's gacha data, first define:

1. stable record identity;
2. source API contract;
3. credential lifetime;
4. import/export schema;
5. pity/category rules;
6. migration path for existing rows.
