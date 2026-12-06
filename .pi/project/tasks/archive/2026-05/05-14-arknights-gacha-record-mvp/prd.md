# Arknights gacha record MVP

## Goal

Make the existing Arknights gacha record work user-testable and reliable as an independent feature track. The MVP should let a user authenticate against the official Hypergryph account-center flow, sync Arknights CN headhunting records, store them locally, and view/export the results through the existing Starward gacha log experience.

## What I Already Know

* The user wants Arknights gacha records implemented first.
* This task is intentionally independent from `.pi/project/tasks/05-13-hypergryph-platformization-prd`.
* Existing WIP already includes Arknights gacha core models and client code under `src/Starward.Core/Gacha/Arknights/`.
* Existing WIP already includes UI/service support under `src/Starward/Features/Gacha/`.
* `AppConfig.ServiceProvider.cs` registers `ArknightsGachaClient` and `ArknightsGachaService`.
* `GameFeatureConfig.cs` wires `GameBiz.arknights_cn` to `GachaLogPage`.
* `GachaLogPage` already contains Arknights branches for service selection, sync commands, manual credential input, WebView credential capture, and Arknights-specific stats.
* `DatabaseService.cs` already creates Arknights gacha category/item tables and indexes.
* A local build was previously verified with `dotnet build src/Starward/Starward.csproj -r win-x64 -v:minimal`.

## Assumptions

* MVP visible scope is `arknights_cn` only.
* Internal implementation may preserve clear extension points for future Arknights channels, but no extra channels should be exposed in MVP UI.
* The implementation should use the official Hypergryph account-center APIs already represented by the WIP client.
* Account token and role token are sensitive and must not be logged.
* Account token and role token must not be persisted in MVP.
* WebView cookies are sensitive credential material and must not be logged or persisted.
* Manual validation with a real account is expected because the upstream API requires user credentials.

## Requirements

* Enable Arknights CN gacha records from the existing `GachaLogPage` flow.
* Keep Arknights channel boundaries explicit enough that future channels can be added without rewriting the MVP flow.
* Support syncing latest records from Hypergryph account-center APIs.
* Support syncing all available records from Hypergryph account-center APIs.
* Support WebView-based credential capture as the primary credential flow.
* Support manual credential entry as a fallback path for testing, recovery, and WebView capture failures.
* Store Arknights gacha categories and items in SQLite.
* Display synced records and Arknights-specific statistics in the existing gacha UI.
* Display Arknights statistics as three sections: limited headhunting, standard headhunting, and kernel headhunting.
* Group limited headhunting records by pool name with a visible separator between pools.
* Support existing JSON and Excel export paths for Arknights records.
* Support existing JSON import path as long as it can be validated without expanding the MVP format scope.
* Handle invalid, expired, or incomplete credentials with clear user-facing errors.
* Use account token, role token, and WebView cookie only for the active sync flow; do not persist token material.

## Open Questions

* None for MVP implementation start.

## Acceptance Criteria

* [ ] Arknights CN appears as a usable gacha-log-supported game only where intended.
* [ ] No non-CN Arknights channel is exposed in MVP UI.
* [ ] Arknights implementation keeps channel/API assumptions localized enough for future channel support.
* [ ] User can obtain credentials through WebView auto-capture.
* [ ] User can enter credentials manually when WebView capture is unavailable.
* [ ] Sync latest records fetches and stores new Arknights records without duplicating existing rows.
* [ ] Sync all records paginates through available categories/history and stops correctly.
* [ ] Records remain visible after app restart.
* [ ] Arknights-specific statistics render without crashing on empty, partial, and populated datasets.
* [ ] Export produces usable JSON and Excel files for synced Arknights records.
* [ ] JSON import works for the existing Arknights export shape, or is explicitly disabled/deferred if validation fails.
* [ ] Invalid or expired credentials fail gracefully without exposing tokens in logs or UI.
* [ ] Account token, role token, and WebView cookie are not written to the database, config files, exported files, or logs.
* [ ] `dotnet build src/Starward/Starward.csproj -r win-x64 -v:minimal` succeeds.
* [ ] A focused manual testing checklist is provided for credential capture, sync latest/all, persistence, stats, import/export, and error handling.

## Definition of Done

* MVP decisions are recorded in this PRD.
* Code follows existing Starward patterns for services, database access, logging, localization, and UI state.
* Sensitive credential data is not logged and is not persisted unless explicitly approved.
* Relevant tests or focused manual validation notes are added where automated testing is not practical.
* Build passes for the Windows target used by the app.
* The feature is ready for user testing with a real Arknights CN account.

## Decision Log

### Credential Acquisition

**Context**: Arknights gacha history APIs require account and role tokens. Existing WIP already contains both WebView capture and manual credential entry paths.

**Decision**: MVP supports both flows. WebView auto-capture is the primary user flow, and manual credential entry is retained as a fallback for testing, recovery, and capture failures.

**Consequences**: This keeps the user-facing path convenient while preserving a practical escape hatch when upstream WebView or request-capture behavior changes. Both paths must apply the same token-safety rules.

### Token Persistence

**Context**: Arknights account and role tokens are sensitive credential material. Persisting them would improve convenience but increases the security and failure-handling burden.

**Decision**: MVP does not persist account token, role token, or WebView cookie. Credential material is used only during the active sync flow.

**Consequences**: Users may need to re-authenticate for later syncs, but the first user-testable version keeps credential risk low and avoids premature encrypted-storage design.

### WebView Cookie Replay

**Context**: WebView capture can obtain account and role tokens from official headhunting API requests, but replaying only those two headers may still receive `UN_LOGIN` from Hypergryph APIs if the request also depends on the WebView session cookie.

**Decision**: WebView capture includes the request `Cookie` header when available, and the Arknights gacha client sends that cookie only for the active sync flow.

**Consequences**: This better mirrors the official WebView request without introducing long-term credential storage. Manual credential entry remains a fallback, but may still fail if the upstream API requires cookie-bound session state.

### Channel Scope

**Context**: The existing implementation targets Hypergryph account-center APIs for Arknights CN. Other Arknights channels may use different account systems or API behavior.

**Decision**: MVP exposes only `arknights_cn` in the UI, while keeping implementation boundaries clear enough to support future Arknights channels later.

**Consequences**: The first version avoids unverified channel behavior but should not hard-code CN assumptions across unrelated layers.

### Import and Export Scope

**Context**: The current WIP already appears to contain JSON export, Excel export, and JSON import support for Arknights gacha records.

**Decision**: MVP keeps the existing JSON and Excel export paths, and keeps JSON import if it validates against the existing Arknights export shape. No additional external standard format is required for MVP.

**Consequences**: User testing gets practical backup and inspection paths without blocking the MVP on broader format compatibility work.

### Validation Level

**Context**: Real Arknights gacha sync requires user credential material and live Hypergryph APIs. The project currently does not have a dedicated automated test project for this feature.

**Decision**: Before user testing, the required quality bar is a successful Windows app build, static review of credential-sensitive paths, and a focused manual testing checklist.

**Consequences**: The MVP can reach user testing quickly while still checking the highest-risk areas. Full automated coverage can be added later when the codebase has a suitable test harness.

### Arknights Gacha Display Sections

**Context**: Official Arknights gacha categories are returned dynamically and should remain stored as raw categories for export and future compatibility, but the user-facing statistics should be easier to scan.

**Decision**: MVP projects stored records into three display sections: `限定寻访`, `标准寻访`, and `中坚寻访`. Stored category names containing `中坚` map to kernel, category or pool names containing `标准` map to standard, and remaining records map to limited. Limited records retain pool-name separators.

**Consequences**: The UI matches the requested three-section structure without changing persisted API category values. If future real-account testing reveals additional official category labels that should not fall back to limited, the display classifier should be tightened with those labels.

## Out of Scope

* Visible Arknights global or bilibili channel support unless separately verified.
* Endfield gacha records.
* Long-term token storage unless explicitly approved.
* Third-party import formats beyond the existing JSON/Excel paths unless chosen later.
* Broad Hypergryph platform abstraction work from the earlier platformization PRD.

## Technical Notes

* `ArknightsGachaClient` targets `https://ak.hypergryph.com`.
* Known account-center endpoints include role info, gacha categories, and gacha history.
* Required request headers include `x-account-token`, `x-role-token`, and potentially the WebView `Cookie` header.
* `ArknightsGachaCredentialWindow` captures credentials from WebView navigation/API requests around the Hypergryph headhunting pages.
* `ArknightsGachaService` appears to handle category paging, database insertion, statistics, JSON export, Excel export, and JSON import.
* Primary implementation risks are credential safety, WebView capture lifecycle, database migration correctness, channel gating, and stats correctness.
