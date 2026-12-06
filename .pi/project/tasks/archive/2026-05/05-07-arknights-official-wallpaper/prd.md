# Arknights official launcher wallpaper parity

## Goal

Replace Starward's Arknights launcher wallpaper with the official Hypergryph launcher visual while keeping the selector/preview assets visually consistent.

## Requirements

* Source the wallpaper from the official Hypergryph launcher local package or official launcher API.
* Replace `bg_arknights.png` with an official-image-derived asset at the expected launcher background size/format.
* Update `thumbnail_arknights.jpg` if it is generated from or visually coupled to the background.
* Preserve `icon_arknights.jpg` unless official launcher icon parity is explicitly needed by the implementation.
* Avoid unrelated UI or launcher behavior changes.

## Acceptance Criteria

* [ ] Arknights launcher background in Starward matches the official Hypergryph launcher Arknights background.
* [ ] Thumbnail/selector preview is consistent with the new background.
* [ ] Asset files retain dimensions and formats suitable for current Starward UI usage.
* [ ] No non-Arknights assets are changed.

## Definition of Done

* Asset provenance is noted in the task or research artifact.
* Build/resource validation passes if available.
* No source code changes are introduced unless required to point existing UI at the new asset.

## Technical Approach

Find the official `theme/arknights/default_background.webp` or current `get_main_bg_image` URL, convert it into Starward's existing asset format, and regenerate the thumbnail from the same source.

## Out of Scope

* Dynamic runtime wallpaper sync from Hypergryph APIs.
* Changing the GameSelector or Background feature behavior.
* Replacing all Arknights branding assets beyond the wallpaper/thumbnail pair.

## Technical Notes

* Current assets:
  * `src/Starward/Assets/Image/bg_arknights.png` — PNG, 1920 x 1080.
  * `src/Starward/Assets/Image/thumbnail_arknights.jpg` — JPEG, 1080 x 608.
  * `src/Starward/Assets/Image/icon_arknights.jpg` — JPEG, 512 x 512.
* Hypergryph launcher Web code uses `qrc:///web/theme/arknights/default_background.webp` fallback and `get_main_bg_image` for online background.
* Research artifact: `../05-07-hypergryph-arknights-download/research/hypergryph-launcher-assets-api.md`.
