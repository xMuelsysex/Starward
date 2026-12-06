# Implement Plan: 明日方舟云游戏支持 contract 研究

## Ordered Steps

1. Verify current code gates.
   - Read `GameFeatureConfig`, `GameLauncherPage`, `CloudGameService`, `CloudGameButton`, `GachaLogPage`, and `CloudGameGachaWindow`.
   - Confirm Arknights cannot show the launcher cloud button.
   - Confirm Arknights cannot enter HoYo cloud process/registry/URL paths.

2. Check official/current evidence.
   - Search for a Hypergryph/Arknights official cloud-game page, endpoint, download, protocol, or client identity.
   - Treat third-party cloud platforms as non-contract evidence.

3. Record task conclusion.
   - Add `design.md` with No-Go decision, privacy risks, and future requirements.
   - Update `prd.md` acceptance criteria after validation.

4. Update code-spec.
   - Add a tracked backend contract that keeps Arknights cloud-game support disabled until an official Hypergryph contract exists.
   - Include wrong/correct examples around HoYo cloud reuse.

5. Validate.
   - `git diff --check`
   - Parse Trellis task JSON.
   - Focused source checks:
     - `arknights_cn` has no `SupportCloudGame = true`.
     - `CloudGameService` does not include Arknights.
     - `CloudGameButton` does not include Hypergryph/Arknights URLs or registry keys.
     - `GachaLogPage` collapses cloud-game gacha for Arknights.

## Rollback Points

If the contract is wrong or incomplete, revert only:

- `.pi/project/tasks/05-21-arknights-cloud-game-contract/design.md`
- `.pi/project/tasks/05-21-arknights-cloud-game-contract/implement.md`
- `.pi/project/tasks/05-21-arknights-cloud-game-contract/prd.md`
- `.pi/project/spec/backend/hypergryph-launcher-content.md`

## Out of Scope Guardrails

- Do not add `SupportCloudGame = true` for Arknights.
- Do not add Arknights to `CloudGameService` or `CloudGameButton`.
- Do not embed unofficial cloud gaming pages.
- Do not capture or persist account credentials for cloud login.
