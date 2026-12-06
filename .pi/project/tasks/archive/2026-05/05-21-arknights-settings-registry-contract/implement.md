# Implement Plan: 明日方舟 Windows 设置与注册表 contract 研究

## Ordered Steps

1. Verify current code gates.
   - Read `GameFeatureConfig`, `GameSettingPage`, `GameSettingService`, and `GameBiz`.
   - Confirm Arknights can open `GameSettingPage`.
   - Confirm Arknights cannot reach HoYo resolution, language, graphics, or HDR writes.

2. Collect read-only local evidence.
   - Inspect registry key names and value kinds only.
   - Do not write or delete registry values.
   - Do not persist user-specific registry values into docs.

3. Record task conclusion.
   - Add `design.md` with key paths, allowed settings, forbidden writes, and future write requirements.
   - Update `prd.md` acceptance criteria after validation.

4. Update code-spec.
   - Add a backend type-safety contract for Hypergryph/Arknights settings registry boundaries.
   - Include wrong/correct examples around `GameBiz.GetGameRegistryKey()` fallback and HoYo writer reuse.

5. Validate.
   - `git diff --check`
   - Parse Trellis task JSON.
   - Focused source checks:
     - `arknights_cn` includes `GameSettingPage`.
     - `IsResolutionSettingEnable` excludes Arknights.
     - `IsLanguageSettingEnable` excludes Arknights.
     - `IsGraphicsSettingEnable` excludes Arknights.
     - no production write to `Software\Hypergryph\Arknights`.

## Rollback Points

If the contract is wrong or incomplete, revert only:

- `.pi/project/tasks/05-21-arknights-settings-registry-contract/design.md`
- `.pi/project/tasks/05-21-arknights-settings-registry-contract/implement.md`
- `.pi/project/tasks/05-21-arknights-settings-registry-contract/prd.md`
- `.pi/project/spec/backend/type-safety.md`

## Out of Scope Guardrails

- Do not add an Arknights settings writer.
- Do not call `Registry.SetValue` for Hypergryph keys.
- Do not change HoYo game settings behavior.
- Do not document user-specific registry values such as account IDs, GUIDs, usernames, or encrypted SDK data.
