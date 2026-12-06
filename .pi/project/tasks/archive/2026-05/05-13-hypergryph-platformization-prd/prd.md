# Hypergryph Platformization PRD

## Goal

Add platform-style support for Hypergryph games in Starward while preserving the existing HoYoPlay architecture and current Arknights compatibility. The first complete sample is `arknights_cn`; other Hypergryph game/channel entries may be visible but must remain capability-gated until official contracts are verified.

## Confirmed Requirements

### GameBiz Matrix

Plan for these Hypergryph `GameBiz` values:

- `arknights_cn`
- `arknights_global`
- `arknights_bilibili`
- `endfield_cn`
- `endfield_global`
- `endfield_bilibili`

`arknights_cn` is the first complete target. Other entries can be visible in the selector, but package-management features stay disabled until official provider contracts are verified.

### Naming and Persistence

- Use full `GameBiz` names everywhere. Do not use short names such as `ak_cn`.
- Installation folder names, persisted identity names, settings, and config identity should use full values such as `arknights_cn` and `endfield_global`.
- Preserve existing `arknights_cn` compatibility. Do not rename or break existing persisted data.

### First-Phase Completion Bar

`arknights_cn` is complete only when all of these capabilities are verified and implemented:

- install
- update
- launch
- uninstall
- repair
- predownload
- package view

If repair, predownload, or package view cannot be verified through reliable official contracts, the first phase is blocked rather than considered complete.

### Architecture

- Follow current Starward patterns; do not introduce a large publisher/game/channel refactor.
- Keep `GameBiz` as the primary Starward identity.
- Add a provider-specific Hypergryph identity model, similar in purpose to HoYoPlay `GameId`, with fields such as app code, channel, sub-channel, and launcher app code.
- Do not pollute HoYoPlay `GameId.FromGameBiz(...)` with Hypergryph identities.
- Normal HoYoPlay service paths must not receive Hypergryph games as if they were HoYoPlay games.
- Reuse the existing RPC install task model where practical for progress UI, pause/resume/stop, planning, download cache, and extraction, but keep provider metadata and validation separate.
- Hardcode only verified Hypergryph parameters, following the existing Starward style for hardcoded official IDs.

### Installation and Local Version

- Installation dialog semantics stay the same: the user selects a parent directory and Starward creates a subfolder.
- The subfolder name must be the full `GameBiz`, for example `arknights_cn`, `arknights_global`, or `endfield_bilibili`.
- Use the existing `config.ini` `game_version` mechanism for Starward-managed version persistence.
- Official launcher local config may be read if verified, but Starward should not write official launcher config.

### Official Install Takeover and Uninstall

- If an official Hypergryph launcher game installation exists, Starward may take over that directory.
- Takeover requires detecting game features and explicit user confirmation before Starward manages the directory.
- Uninstall follows existing Starward logic for now, including existing safeguards and confirmation behavior.
- Do not add a new `.starward-managed.json` marker in the first phase.

### Custom Launch Fallback

- For unverified game/channel entries, support custom executable path plus optional launch arguments.
- Custom launch unlocks launch only. It must not unlock install, update, repair, predownload, or package view.
- Store custom launch target as a dedicated Hypergryph/non-HoYoPlay launch setting, not as a reused "third-party tool" semantic.
- Migrate old Hypergryph/Arknights third-party tool settings into the new custom launch fields for Hypergryph `GameBiz` values.
- Keep old fallback compatibility for one version after migration, then it can be removed later after validation.

### Package Management Contracts

- Use only official endpoint-returned download URLs.
- Metadata cache is display-only. Install, update, repair, and predownload execution must refetch latest official metadata before planning the task.
- Each split package must verify MD5 after download and before extraction.
- File-level checksum/manifest is required for repair.
- Split archive extraction must be verified with real official packages.
- Disk-space checks should conservatively include download cache, compressed packages, extraction workspace, and final install footprint.
- Download concurrency should reuse existing global Starward settings.
- Reuse existing task cache behavior unless a later implementation task explicitly changes it.
- Do not support hardlinks in the first Hypergryph phase.

### Predownload, Repair, and Package View

- Predownload is available only if an official endpoint clearly returns a future-version or staged package signal.
- Do not invent a separate patch system unless an official contract proves one is needed; game-internal patching is out of scope.
- Repair must be real file-list/hash based repair. A full re-download action is not accepted as repair.
- Package view is a hard requirement for `arknights_cn` and must show verified official package/list information.

### Research and Safety Boundaries

Each package-management capability requires a research record and official contract evidence.

Evidence priority:

1. Official public pages, APIs, and launcher endpoints.
2. Local official launcher config, resources, and logs.
3. Static reading or normal traffic observation, only if explicitly approved.

Out of bounds:

- modifying official launchers;
- bypassing authentication;
- anti-cheat interference;
- relying on account tokens, device secrets, or private credentials for first-phase downloads.

If a package endpoint requires account login, bearer token, device secret, or launcher-private auth, that capability is unsupported in the first phase.

### UI and UX

- Show Hypergryph games after HoYoverse games in the selector.
- Server/channel matrix can be visible, but unverified package management stays disabled.
- Do not add a selector badge for unverified entries; explain limitations on the launcher page instead.
- Use neutral unsupported copy, such as "当前渠道的安装更新暂未支持，可配置自定义启动程序。"
- Do not reuse miHoYo/HoYoLAB icons for Hypergryph games.
- Prefer official visual assets. If missing, use placeholder plus visible text.
- Do not use Arknights assets for Endfield.
- No announcement/news feed in the first phase.
- First PRD scope is launcher and settings only. Existing Arknights gacha support is not part of this PRD.

### Localization

- Add new core strings at least for `zh-CN` and `en-US`.
- Other languages may fall back.

## Acceptance Criteria

- [ ] `arknights_cn` keeps existing identity compatibility and uses full `GameBiz` naming in install folders and persistence.
- [ ] Hypergryph provider identity is separate from HoYoPlay `GameId`.
- [ ] HoYoPlay package/update/repair/predownload paths cannot accidentally run for Hypergryph games.
- [ ] `arknights_cn` install/update/launch/uninstall/repair/predownload/package view are all implemented only from verified official contracts.
- [ ] Unsupported Hypergryph game/channel entries can be displayed but package-management capabilities are disabled.
- [ ] Custom executable plus launch arguments work for unverified entries and do not unlock package management.
- [ ] Package execution refetches official metadata and never executes from display cache.
- [ ] Every downloaded split package verifies MD5 before extraction.
- [ ] Repair uses a verified file manifest and file-level hashes.
- [ ] Predownload appears only for verified future/staged package metadata.
- [ ] Logs redact tokens, cookies, signed URL query values, authorization headers, and device secrets.
- [ ] New user-facing strings exist at least in `zh-CN` and `en-US`.
- [ ] Automated tests cover metadata parsing, capability gating, task planning, checksum failure, and unsupported-channel behavior.
- [ ] Manual/pre-release validation covers real split-package extraction and full-size download where CI is impractical.

## Technical Approach

Use an incremental architecture that mirrors existing Starward service boundaries:

1. Research and document official Hypergryph package contracts before enabling any package capability.
2. Introduce Hypergryph-specific identity and metadata models in the Core/provider layer.
3. Add UI selector and launcher/settings capability gates using `GameBiz` as the persistent identity.
4. Adapt the existing RPC install task model for verified Hypergryph packages, with provider-specific metadata validation and package planning.
5. Implement repair, predownload, and package view only after their official contracts are proven.

## Implementation Plan

### Phase 1: Research and Contract Proof

- Verify `arknights_cn` app code/channel/sub-channel/launcher app code.
- Capture official metadata response fields for package list, version, total size, package URLs, package MD5, and any file manifest.
- Prove split archive extraction using a real official package sample.
- Determine whether official metadata exposes predownload/future package information.
- Document unsupported channels and blocked capabilities.

### Phase 2: Identity, Selector, and Launch Fallback

- Add/normalize Hypergryph `GameBiz` values.
- Add Hypergryph identity mapping separate from HoYoPlay `GameId`.
- Show Hypergryph entries after HoYoverse entries.
- Add custom executable plus launch arguments for unsupported entries.
- Migrate old Arknights/Hypergryph third-party tool launch settings into custom launch fields.

### Phase 3: `arknights_cn` Package Management

- Implement official metadata fetching and validation.
- Implement package view from verified metadata.
- Implement install/update using existing RPC task infrastructure.
- Verify split package MD5 and extraction.
- Persist `config.ini` version through existing Starward mechanism.
- Implement takeover confirmation for existing official installations.

### Phase 4: Repair, Predownload, and Hardening

- Implement repair only with verified file manifest/hash contract.
- Implement predownload only with verified future/staged package signal.
- Add disk-space checks, cancellation/failure behavior, and logging redaction review.
- Add automated tests and manual validation notes.

## Out of Scope

- Large publisher/game/channel architecture refactor.
- Writing official Hypergryph launcher config.
- News/announcement feed.
- Arknights gacha changes.
- Authenticated/token/device-secret package download flows.
- Mirrors, scraped links, guessed CDN paths, or third-party package sources.
- Hardlink support in the first Hypergryph phase.
- Using Arknights assets as Endfield placeholders.

## Code-Spec Context

Read these specs before implementation:

- `.pi/project/spec/backend/external-package-providers.md`
- `.pi/project/spec/guides/external-provider-research-guide.md`
- `.pi/project/spec/backend/type-safety.md`
- `.pi/project/spec/frontend/type-safety.md`
- `.pi/project/spec/guides/cross-layer-thinking-guide.md`
- `.pi/project/spec/guides/pre-implementation-checklist.md`

## Known Existing Code Context

- `src/Starward.Core/GameBiz.cs` already contains Arknights-related identity values including `arknights_cn`.
- `src/Starward.Core/Hypergryph/HypergryphClient.cs` and `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs` already contain initial Hypergryph package metadata code.
- Existing verified CN endpoint shape has been observed through `GetLatestArknightsGameAsync`.
- Current launcher/package services have partial `arknights_cn` special cases and HoYoPlay-only gates for repair/predownload.
- Existing install flow writes `config.ini` with `game_version`, `channel`, `sub_channel`, and `game_biz`.
- Existing uninstall service deletes the configured install path with existing guards and confirmation behavior.
