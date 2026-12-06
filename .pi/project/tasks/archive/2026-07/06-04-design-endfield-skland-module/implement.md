# Implementation Plan: Endfield Skland Module

## Preconditions

- User has approved MVP scope: Endfield account/card detail only.
- User has approved initial server scope: `endfield_cn` and `endfield_bilibili`; not Global.
- Do not implement sign-in or gacha history in this task.

## Ordered Checklist

### 1. Core models and API

- [x] Add Endfield card/detail models under `src/Starward.Core/Skland/`.
- [x] Extend binding models with Endfield role metadata (`roles`, `defaultRole`, optional delete/banned flags).
- [x] Add `SklandApiResponse<SklandEndfieldCardData>` to `SklandJsonContext`.
- [x] Add `GetEndfieldCardAsync` to `SklandClient` using existing signed headers.
- [x] Ensure nested `data.detail` is handled explicitly and missing detail fails clearly.

### 2. Service mapping

- [x] Add Endfield binding/role selection helper in `SklandService`.
- [x] Split login completion into Arknights and Endfield branches after shared scan/cred/binding steps.
- [x] Introduce shared page result or separate branch-safe result model to avoid forcing Endfield into Arknights types.
- [x] Map Endfield card detail to overview stats, progression stats, world/base sections, and character view models.
- [x] Update refresh logic to call the correct branch based on stored result game biz.

### 3. UI adaptation

- [x] Update `SklandPage` state to handle game-specific section headings and character collections.
- [x] Keep Arknights UI behavior unchanged.
- [x] Add Endfield character card template or branch-specific display fields.
- [x] Replace Arknights-only filters in Endfield mode with Endfield filters: profession, rarity, optional property/element, search.
- [x] Update character click dialog for Endfield role/weapon/equipment details.

### 4. Feature exposure

- [x] Update `GameFeatureConfig` to include `SklandPage` for `endfield_cn` and `endfield_bilibili` only.
- [x] Update `SklandPage.IsSklandSupported` consistently.
- [x] Update contract tests for Endfield page support expectations.

### 5. Validation

- [x] Build target projects.
- [x] Run contract tests.
- [x] If model tests are available/practical, add mocked JSON smoke coverage for Endfield card detail and binding selection.
- [x] Manual smoke checklist: navigation entry visible for Endfield CN/Bilibili, hidden for Global; Arknights page still works; unsupported account errors are readable.

## Risky Files / Rollback Points

- `src/Starward/Features/Skland/SklandPage.xaml`: avoid large copy-paste; prefer small conditional templates or shared controls.
- `src/Starward/Features/Skland/SklandPage.xaml.cs`: highest risk for mixing Arknights and Endfield state; use explicit branches and clear model names.
- `src/Starward/Features/Skland/SklandService.cs`: keep authentication shared and game-specific mapping isolated.
- `src/Starward.Core/Skland/SklandClient.cs`: do not change existing signature generation semantics unless tests prove necessary.
- `src/Starward/Features/GameFeatureConfig.cs` and contract tests: update together.

Rollback: revert feature config first to hide the page for Endfield, then revert service/UI branches if needed.

## Validation Commands

Use repository-standard commands if available; otherwise:

```bash
dotnet build "src/Starward.sln"
dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj"
```

If solution path differs, discover with `find src -name "*.sln"` before running.

## Out-of-Scope Checks

Before starting implementation, verify the diff does not include:

- Endfield sign-in endpoint implementation.
- Endfield gacha history UI inside Skland page.
- Persistent Skland credential storage.
- Global Endfield Skland exposure.
- A duplicate Skland signing/authentication implementation.
