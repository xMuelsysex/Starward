# Implement Plan: 鹰角游戏专用平台框架

## Current Phase

Planning only. This is a follow-up task and should not be implemented inside `05-21-arknights-in-game-announcement-window`.

## Phase 1 - Pre-Development Checks

1. Read relevant specs:
   - `.pi/project/spec/backend/type-safety.md`
   - `.pi/project/spec/backend/external-package-providers.md`
   - `.pi/project/spec/backend/hypergryph-launcher-content.md`
   - `.pi/project/spec/frontend/type-safety.md`
2. Inspect current code paths:
   - `src/Starward.Core/GameBiz.cs`
   - `src/Starward.Core/Hypergryph/HypergryphGameId.cs`
   - `src/Starward.Core/Hypergryph/HypergryphClient.cs`
   - `src/Starward.Core/Hypergryph/HypergryphGamePackage.cs`
   - `src/Starward.Core/HoYoPlay/GameId.cs`
   - `src/Starward.Core/HoYoPlay/LauncherId.cs`
   - `src/Starward.Core/HoYoPlay/GameConfig.cs`
   - `src/Starward/Features/HoYoPlay/HoYoPlayService.cs`
   - `src/Starward/Features/GameLauncher/GameLauncherService.cs`
   - `src/Starward/Features/GameLauncher/HypergryphLauncherContentService.cs`
   - `src/Starward/Features/GameInstall/GameInstallService.cs`
   - `src/Starward.RPC/GameInstall/GamePackageService.cs`
3. Confirm scope remains framework-only; do not implement unverified capabilities.
4. Reuse/learn from HoYoPlay where provider-neutral:
   - Before introducing a new Hypergryph structure or asking for a design decision, first compare the existing HoYoPlay/Starward structure; if there is a provider-neutral pattern that fits, reuse it without adding a new decision branch.
   - `GameBiz` remains persisted identity and `GameBiz.Game` represents product family; do not add `GameKey` / `ProductKey` in stage 1.
   - Keep provider request identity separate from Starward business identity.
   - Reuse existing `GamePackage` and RPC task models after Hypergryph package validation.
   - Preserve current `arknights_cn -> "arknights"` temporary install task id, and avoid future Hypergryph task id collisions because Starward `GameId.Equals` compares `Id` only.
   - Keep display metadata cache separate from execution metadata refetch.
   - Keep HoYoPlay-only `GameId` / `LauncherId` null for Hypergryph games.

## Phase 2 - Add Core Models

Add model files under `src/Starward.Core/Hypergryph/`:

- `HypergryphGameDescriptor.cs`
- `HypergryphGameCapability.cs`
- `HypergryphGameRegistry.cs`

Model content:

- `HypergryphGameDescriptor` with `GameBiz`, optional `LauncherIdentity`, optional `LocalIdentity`, and required `Capability`.
- `HypergryphLauncherIdentity`
- `HypergryphLocalGameIdentity`
- `HypergryphGameCapability`
- `HypergryphGameCapabilityKind`
- static `HypergryphGameRegistry`

Implementation details:

- Use `public sealed record` for descriptor/identity/capability contract types because they are static immutable-ish in-code contracts, not mutable JSON DTOs.
- Use file-scoped namespace `Starward.Core.Hypergryph` to match nearby files.
- Do not add these registry/descriptor types to `HypergryphJsonContext`; they are not serialized external API payloads.
- Do not register any new DI service in stage 1; this task adds core static registry and updates existing callers.
- Keep comments concise and consistent with existing Chinese code comments when comments are needed.

Do not add `GameKey` / `ProductKey` in stage 1. Use `descriptor.GameBiz.Game` when product-family information is needed.

Registry implementation style:

- Follow existing HoYoPlay/Starward static mapping style: static descriptor instances plus `GameBiz` switch, similar to `GameId.FromGameBiz(...)`, `LauncherId.FromGameBiz(...)`, and `GameFeatureConfig.FromGameBiz(...)`.
- Do not introduce a dictionary or public `All` enumeration in stage 1; current callers only need lookup by `GameBiz`.
- Give every known Hypergryph game an independent static descriptor instance, even if it is unverified and all capabilities are false.
- Return `null` for unknown `GameBiz`; do not synthesize disabled descriptors for unknown values.

Registry initial data:

- `arknights_cn` with verified launcher identity, local identity, and verified package/feed capabilities.
- `arknights_global`, `arknights_bilibili`, `endfield_cn`, `endfield_global`, `endfield_bilibili` as known but no identity and no capabilities.

## Phase 3 - Adapt HypergryphGameId

Update `HypergryphGameId`:

- `FromGameBiz(...)` reads `HypergryphGameRegistry.FromGameBiz(...)`.
- Returns null when descriptor or `LauncherIdentity` is absent.
- `IsKnownGameBiz(...)` delegates to registry.
- Capability properties delegate to registry-level effective capability checks:
  - package install -> `PackageInstall`, and effective install must also require `PackageMetadata` plus `LauncherIdentity`
  - package view -> `PackageMetadata`
  - repair -> `Repair`
  - predownload -> `Predownload`

Keep public property names for compatibility. Do not add `[Obsolete]` in stage 1.

## Phase 4 - Migrate Gating Entrypoints

Update `GameLauncherService`:

- `IsHypergryphGame(...)` -> `HypergryphGameRegistry.IsKnown(...)`.
- `CanCheckGamePackage(...)` -> `PackageMetadata`.
- `CanInstallGamePackage(...)` -> `PackageInstall`.
- `CanRepairGame(...)` -> `Repair`.
- `CanPreDownloadGame(...)` -> `Predownload`.
- `GetLatestGameVersionAsync(GameBiz)` must not call Hypergryph metadata unless `PackageMetadata` effective capability is true; known-but-unsupported Hypergryph games should fail before provider API calls.
- `GetGameExeName(GameBiz)` for Hypergryph games uses `LocalIdentity.ExecutableName`; HoYoPlay switch remains unchanged.
- Do not change default installation path generation to use `DefaultInstallFolderName` in stage 1; existing `Path.Combine(baseFolder, GameBiz)` behavior remains.

Update `HypergryphLauncherContentService`:

- Return null unless `LauncherFeed` capability is true.
- Build the compatibility `HypergryphGameId` from `HypergryphGameId.FromGameBiz(gameBiz)` after the capability gate.
- Prefer calling the generic `HypergryphClient.GetLauncherContentAsync(hypergryphGameId, ...)` instead of the Arknights-specific convenience method in this service, so future verified games can reuse the same path.

Update `HypergryphClient` defensively:

- `GetLatestGameAsync(...)` should gate metadata fetching with `HypergryphGameCapabilityKind.PackageMetadata`, not `PackageInstall`.
- Install/update execution paths must still gate with `PackageInstall` before executable task planning.
- `GetLauncherContentAsync(...)` should replace the hard-coded `gameId.GameBiz != GameBiz.arknights_cn` support check with `HypergryphGameRegistry.HasCapability(gameId.GameBiz, HypergryphGameCapabilityKind.LauncherFeed)`.
- Keep behavior unchanged for stage 1 because only `arknights_cn` has package metadata/install and launcher feed enabled.

Avoid broad execution-path signature changes in this task. Do not attempt a global replacement of every `HypergryphGameId.FromGameBiz(...)` call in stage 1; non-critical UI helpers and execution paths may continue using the adapter after it delegates to registry.

Keep existing Arknights-specific convenience methods such as `GetLatestArknightsGameAsync(...)` and `GetArknightsLauncherContentAsync(...)` in stage 1. They should continue to build a compatibility `HypergryphGameId` through `HypergryphGameId.FromGameBiz(GameBiz.arknights_cn)` and then call the generic methods.

## Phase 5 - Tests / Verification

Minimum static checks:

```bash
rg "GameBiz\.arknights_cn|IsKnownGameBiz|HasVerifiedPackageContract|HasVerifiedPackageViewContract|CanCheckGamePackage|CanInstallGamePackage" "src/Starward.Core" "src/Starward" "src/Starward.RPC" -n
```

Expected manual assertions:

- `GameId.FromGameBiz(GameBiz.arknights_cn)` remains null.
- `LauncherId.FromGameBiz(GameBiz.arknights_cn)` remains null.
- `HypergryphGameRegistry.IsKnown(GameBiz.endfield_cn)` is true.
- `HypergryphGameId.FromGameBiz(GameBiz.endfield_cn)` is null.
- `GameLauncherService.CanCheckGamePackage(GameBiz.arknights_cn)` is true.
- `GameLauncherService.CanInstallGamePackage(GameBiz.arknights_cn)` is true.
- Repair, predownload, announcement window, and announcement red dot remain false for all Hypergryph games.
- `HypergryphLauncherContentService` still only returns content for `arknights_cn`.
- HoYoPlay games keep existing behavior.

Build validation:

```powershell
./build.ps1 -Architecture x64
```

There is no dedicated test project in the current repository layout, so stage-1 verification relies on static checks, build validation, and focused manual assertions unless a future task adds tests.

## Phase 6 - Spec Update

After implementation, update executable specs if behavior or contracts changed:

- `.pi/project/spec/backend/external-package-providers.md`
- `.pi/project/spec/backend/hypergryph-launcher-content.md`
- `.pi/project/spec/backend/type-safety.md`

Record:

- Registry as the new Hypergryph capability truth source.
- Known vs verified capability distinction.
- `HypergryphGameId` compatibility role.

## Remaining Grill Defaults

User confirmed remaining grill decisions should follow the recommended answer. Apply this by checking existing HoYoPlay/Starward provider-neutral structures first; reuse or mirror them where they fit, otherwise choose the smallest contract-first option that avoids overdesign.

## Non-Goals During Implementation

- Do not add or enable Endfield package/feed contracts.
- Do not add announcement window UI.
- Do not add red-dot state.
- Do not implement repair/predownload.
- Do not modify HoYoPlay models into generic providers.
- Do not add remote/local JSON capability configuration.
- Do not add Hypergryph package metadata cache or a full `HypergryphService`.
- Do not route page/navigation decisions through `HypergryphGameRegistry`; keep `GameFeatureConfig` separate.
- Do not modify `GameBiz.IsKnown()` to depend on provider registries.
