# Implement Plan: Hypergryph 非国服渠道与 Endfield provider contract 研究

## Ordered Steps

1. Verify current registry state.
   - Read `HypergryphGameRegistry`, `HypergryphGameId`, `HypergryphGameCapability`, and package-provider spec.
   - Confirm target GameBiz entries are known but capability-disabled.

2. Check current public evidence.
   - Search official/public pages for Arknights Global, Bilibili channel, and Endfield.
   - Treat brand/page existence as insufficient without appcode/channel/sub_channel/package endpoint proof.

3. Record matrix.
   - Add `design.md` with per-GameBiz provider and capability status.
   - Update `prd.md` acceptance criteria.

4. Update code-spec.
   - Add tracked package-provider matrix for non-CN Hypergryph and Endfield entries.
   - Include wrong/correct examples around copying `arknights_cn` identity.

5. Validate.
   - `git diff --check`
   - Parse Trellis task JSON.
   - Focused source checks:
     - only `arknights_cn` has `LauncherIdentity`;
     - target entries have empty capability;
     - `HypergryphGameId.FromGameBiz(...)` returns null for target entries.

## Rollback Points

If the matrix is wrong or incomplete, revert only:

- `.pi/project/tasks/05-21-hypergryph-non-cn-channel-contracts/design.md`
- `.pi/project/tasks/05-21-hypergryph-non-cn-channel-contracts/implement.md`
- `.pi/project/tasks/05-21-hypergryph-non-cn-channel-contracts/prd.md`
- `.pi/project/spec/backend/external-package-providers.md`

## Out of Scope Guardrails

- Do not enable capabilities.
- Do not add launcher identity fields.
- Do not infer provider support from game family or server suffix.
- Do not add account/token flows.
