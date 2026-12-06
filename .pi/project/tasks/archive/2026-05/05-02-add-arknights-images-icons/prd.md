# Add Arknights Images and Icons

## Goal

Add missing Arknights visual assets so the already-visible Arknights entry looks complete in Starward's game selector and launcher surfaces.

## What I already know

* Arknights is already represented as `GameBiz.arknights_cn`.
* Arknights currently appears in the game selector without HoYoPlay `GameInfo`.
* Existing game selector icons use `GameBizIcon.GameBizToIcon`.
* Existing selector display cards use `GameBizDisplay` values from HoYoPlay `GameInfo`, with `Transparent.png` as fallback.
* Starward pulls most static assets from the `Starward.Assets` NuGet package, which contributes files under `Assets/Image`.
* The repository can also include local files under `src/Starward/Assets/**`; the project file copies them to output.

## Assumptions

* This task should support the China server Arknights entry currently present in the app.
* Official or authoritative public Arknights imagery should be preferred over generated or unofficial fan assets.
* Local assets should follow existing naming conventions and be referenced via `ms-appx:///Assets/Image/...`.
* No new package dependency should be introduced just to support static images.

## Open Questions

* None currently blocking. The user asked for autonomous collection and continuation.

## Requirements

* Add Arknights static image assets to the app output.
* Show a real Arknights game icon in the pinned/current game selector icon.
* Show a real Arknights icon and/or logo in the full game selector display card instead of only transparent placeholders.
* Provide a sensible fallback launcher background for Arknights when no custom/cached background exists.
* Keep the implementation scoped to Arknights visual fallback support.
* Record collected asset sources in `research/`.

## Acceptance Criteria

* [ ] Selecting or pinning `GameBiz.arknights_cn` displays an Arknights icon instead of `Transparent.png`.
* [ ] The full game selector card for Arknights displays either an Arknights logo or fallback name with non-transparent Arknights artwork.
* [ ] Arknights launcher background fallback uses an Arknights image when no downloaded/custom background is available.
* [ ] New asset filenames are stable and referenced consistently.
* [ ] Project build/type-check is attempted; any unavailable local tooling is reported.

## Definition of Done

* Tests added/updated where appropriate.
* Lint/type-check/build verification attempted.
* Asset source notes saved under `research/`.
* Spec update considered before finishing.

## Out of Scope

* Download/update/repair/game package information for Arknights.
* Adding Arknights API integration beyond visual fallbacks.
* Supporting non-CN Arknights servers unless already present.
* Changing the shared `Starward.Assets` NuGet package itself.

## Technical Notes

* `src/Starward/Starward.csproj` references `Starward.Assets` and copies local `Assets/**`.
* `src/Starward/Features/GameSelector/GameBizIcon.cs` maps known game families to local icon assets.
* `src/Starward/Features/GameSelector/GameBizDisplay.cs` currently falls back to `Transparent.png` when no `GameInfo` display assets exist.
* `src/Starward/Features/Background/BackgroundService.cs` has fallback background logic in `GetFallbackBackgroundImage`.
* Existing static URI pattern: `ms-appx:///Assets/Image/icon_ys.jpg`.
