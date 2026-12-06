# Implement Plan: 明日方舟硬链接安装支持风险研究

## Ordered Steps

1. Verify current code gates.
   - Read `GameFeatureConfig`, `InstallGameDialog`, `GameInstallService`, `GamePackageService`, and `GameInstallHelper`.
   - Confirm Arknights does not expose hardlink UI or set `SupportHardLink`.

2. Review Hypergryph package shape.
   - Read `HypergryphGamePackageConverter` and package metadata spec.
   - Confirm current metadata proves split package archive checksums, not final installed file reuse.

3. Record task conclusion.
   - Add `design.md` with No-Go decision, risks, and future proof requirements.
   - Update `prd.md` acceptance criteria.

4. Update code-spec.
   - Add a tracked backend package-provider contract for Hypergryph hardlink support.
   - Include wrong/correct examples around enabling `SupportHardLink`.

5. Validate.
   - `git diff --check`
   - Parse Trellis task JSON.
   - Focused source checks:
     - `arknights_cn` has no `SupportHardLink = true`.
     - Hypergryph package converter maps `packs[]` to compressed packages.
     - existing hardlink flow validates source MD5 before linking.

## Rollback Points

If the contract is wrong or incomplete, revert only:

- `.pi/project/tasks/05-21-arknights-hardlink-support-research/design.md`
- `.pi/project/tasks/05-21-arknights-hardlink-support-research/implement.md`
- `.pi/project/tasks/05-21-arknights-hardlink-support-research/prd.md`
- `.pi/project/spec/backend/external-package-providers.md`

## Out of Scope Guardrails

- Do not add `SupportHardLink = true` for Arknights.
- Do not modify RPC install or hardlink code.
- Do not infer final file paths from split package names.
- Do not hardlink mutable account/cache/local state files.
