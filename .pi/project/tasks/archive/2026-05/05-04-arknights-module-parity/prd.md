# test and complete Arknights module parity

## Goal

Autonomously test the newly added Arknights module, compare it with the existing Starward game modules, identify missing user-facing or integration capabilities, and implement the missing pieces needed for a coherent baseline experience.

## What I already know

* The user wants autonomous testing and completion, not a question-heavy planning loop.
* The repository is a WinUI/.NET Starward app; build and runtime verification must happen on Windows.
* Arknights code already exists in gacha, game selector, localization, DI registration, and game identity areas.
* Windows verification should include compiling on Windows and opening the built exe to inspect the app.
* Existing dirty files under `.claude/worktrees/` predate this task and must not be committed or reverted as part of this work.

## Assumptions (temporary)

* "Other modules" means the established game modules currently supported by Starward, especially their launcher/selector/gacha integration surfaces.
* Missing features should be filled conservatively using existing Starward patterns instead of inventing a new architecture.
* Arknights parity does not require implementing HoYo-specific features that do not map to Arknights, such as HoYoPlay launcher APIs or HoYoLAB game records.

## Open Questions

* None currently blocking; proceed by deriving scope from repository patterns and runtime testing.

## Requirements (evolving)

* Inventory Arknights support across game identity, selector UI, assets/icons, launcher page, gacha page, import/export, database setup, localization, and service registration.
* Compare Arknights behavior with Genshin, Star Rail, BH3, and ZZZ patterns to find parity gaps.
* Implement missing Arknights-specific behavior that is necessary for baseline module usability.
* Avoid adding unsupported or misleading HoYo-specific features to Arknights screens.
* Reduce Arknights headhunting sync friction by offering an official Hypergryph Account Center WebView flow that can capture the current UID/account-token/role-token automatically when feasible.
* Keep manual UID/token entry available as a fallback when WebView capture cannot obtain the required credentials.
* Preserve existing game behavior for all other modules.
* Compile on Windows and open the generated exe for visual/runtime inspection.

## Acceptance Criteria (evolving)

* [x] A gap analysis artifact exists under `research/`.
* [x] Missing Arknights baseline features identified by the analysis are implemented or explicitly marked out of scope.
* [x] Arknights gacha records can be synced through a less manual official Account Center path, or the limitation is documented if capture proves infeasible.
* [x] Existing non-Arknights modules continue to compile.
* [x] Windows build succeeds.
* [x] The built Starward exe is opened on Windows for inspection.
* [x] Any limitations found during visual inspection are either fixed or documented.

## Definition of Done (team quality bar)

* Tests or focused verification commands are run where practical.
* Lint/type-check/build are green, or any blocking environmental issue is documented.
* Spec update is considered before wrap-up.
* No unrelated user or pre-existing worktree changes are reverted.

## Out of Scope (explicit)

* Adding full Arknights gameplay record pages unless repository analysis shows an existing service contract ready to support them.
* Adding unsupported Arknights launcher install/update flows if no reliable upstream package/source pattern exists in the repo.
* Pushing commits or creating branches unless the user explicitly asks.

## Technical Notes

* Relevant starting files discovered: `src/Starward.Core/GameBiz.cs`, `src/Starward/Features/GameSelector/*`, `src/Starward/Features/GameLauncher/*`, `src/Starward/Features/Gacha/*`, `src/Starward.Core/Gacha/Arknights/*`, `src/Starward/AppConfig.ServiceProvider.cs`.
* Follow Starward's existing WinUI, service, SQLite/Dapper, and game module patterns.
* Verification on 2026-05-05 used Windows `dotnet.exe` from a Windows-local temp copy because direct WSL/UNC builds hit unrelated proto/manifest path issues. Debug `win-x64` build passed with warnings only; the Debug output exe opened and showed a responsive `Starward` window. Direct publish output was also produced, but unpackaged publish runtime hit a local WinRT `InvalidCastException`; that limitation is documented as an environment/runtime inspection caveat rather than an Arknights code issue.
* Follow-up verification on 2026-05-05 after adding Arknights Account Center WebView capture used the same Windows-local temp copy approach. Debug `win-x64` build passed with 0 errors and existing warnings only; the final run reported 116 warnings from pre-existing nullable/trimming areas. The Debug output exe was opened and the `Starward` process was responsive.
