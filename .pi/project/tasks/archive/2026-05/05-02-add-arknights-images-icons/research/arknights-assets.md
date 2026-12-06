# Research: Arknights assets

- Query: Find official or authoritative public Arknights CN assets for Starward selector icons, display card art, title/logo art, and launcher fallback background.
- Scope: mixed
- Date: 2026-05-02

## Findings

### Files Found

- `.pi/project/tasks/05-02-add-arknights-images-icons/prd.md` - task requirements and acceptance criteria for Arknights visual fallback support.
- `src/Starward/Starward.csproj` - `Starward.Assets` package is referenced and local `Assets\**` are copied to output (`src/Starward/Starward.csproj:54`, `src/Starward/Starward.csproj:73`).
- `src/Starward/Features/GameSelector/GameBizIcon.cs` - maps game family to selector icon URI and currently falls back to `Transparent.png` for unknown games (`src/Starward/Features/GameSelector/GameBizIcon.cs:107`).
- `src/Starward/Features/GameSelector/GameBizDisplay.cs` - selector display model uses `Transparent.png` for missing thumbnail/logo/icon and falls back to `Servers.FirstOrDefault()?.GameIcon` for icon (`src/Starward/Features/GameSelector/GameBizDisplay.cs:12`, `src/Starward/Features/GameSelector/GameBizDisplay.cs:21`).
- `src/Starward/Features/GameSelector/GameSelector.xaml.cs` - Arknights CN is manually added to selector displays without HoYoPlay `GameInfo` (`src/Starward/Features/GameSelector/GameSelector.xaml.cs:596`).
- `src/Starward/Features/Background/BackgroundService.cs` - launcher fallback background resolves a cached/custom background name first, then falls back to bundled `UI_CutScene_1130320101A.png` (`src/Starward/Features/Background/BackgroundService.cs:188`).
- `src/Starward.Core/GameBiz.cs` - `arknights` and `arknights_cn` are known game identifiers (`src/Starward.Core/GameBiz.cs:56`, `src/Starward.Core/GameBiz.cs:85`, `src/Starward.Core/GameBiz.cs:113`).

### Code Patterns

- Static app assets are addressed through `ms-appx:///Assets/Image/<file>` in selector/gacha/UI code, e.g. `icon_ys.jpg`, `icon_sr.jpg`, and `icon_zzz.jpg` (`src/Starward/Features/GameSelector/GameBizIcon.cs:111`).
- Game selector family icons are keyed by `gameBiz.Game`, not full server id, so Arknights should be added beside `bh3`, `hk4e`, `hkrpg`, and `nap` (`src/Starward/Features/GameSelector/GameBizIcon.cs:109`).
- `GameBizDisplay.IconUrl` can pick up the Arknights icon from the generated `Servers` list once `GameBizToIcon` knows `GameBiz.arknights`; thumbnail and logo need explicit fallback handling if non-transparent card art is required (`src/Starward/Features/GameSelector/GameBizDisplay.cs:21`).
- Bundled local files under `src/Starward/Assets/Image/` will be copied to app output by the existing project rule; no new package dependency is needed (`src/Starward/Starward.csproj:73`).

### External References

- Official CN website: `https://ak.hypergryph.com/`
  - Public page title is `明日方舟 - Arknights`; page metadata identifies the official Arknights CN site.
  - Official page links to Apple App Store (`https://itunes.apple.com/cn/app/id1454663939?mt=8`) and TapTap (`https://www.taptap.cn/app/70253?...`) from its download/media link map.
  - The page embeds SVG definitions for title/logo-style art:
    - `svg_def-title_arknights`, viewBox `0 0 254 119`.
    - `svg_def-logo_rhodes_island`, viewBox `0 0 459.1 374.4`.
  - These are embedded SVG paths, not separate image URLs. They are suitable as an official source for a rendered transparent PNG/SVG title asset if the project accepts converting embedded official SVG art.
- Apple iTunes Lookup API: `https://itunes.apple.com/lookup?id=1454663939&country=cn`
  - Seller: `Shanghai Hypergryph Network Technology Co., Ltd.`
  - Bundle id: `com.hypergryph.arknights`
  - Current version observed: `2.7.31`
  - App icon candidate: `artworkUrl512`
    - `https://is1-ssl.mzstatic.com/image/thumb/Purple211/v4/ed/3c/cc/ed3ccc4c-5dd8-5efa-cffb-a101ef18a08d/AppIcon-0-0-1x_U007emarketing-0-8-0-85-220.png/512x512bb.jpg`
    - Verified by `file`: JPEG, 512 x 512.
- TapTap app listing: `https://www.taptap.cn/app/70253`
  - App icon candidate:
    - `https://img-tc.tapimg.com/market/images/2ea1a63c45fe294d36e29e348d441ea3.png/_tap_appicon.jpg`
    - Verified by `file`: PNG, 270 x 270, RGBA.
  - Store banner/card candidate:
    - `https://img-tc.tapimg.com/market/images/a48eed3455c85cdb6c7d622844c0a0a8.jpg/_tap_banner.jpg`
    - Verified by `file`: JPEG, 1080 x 608.
- Official CDN assets found from `https://ak.hypergryph.com/`:
  - Current homepage/news card banners are event-specific and not stable branding assets, e.g. `https://web.hycdn.cn/upload/image/20260430/53237fa864196fc21e74316578072999.jpg`, JPEG 1277 x 749.
  - Official theme/activity covers include full 16:9 images suitable for a launcher fallback if content-specific art is acceptable:
    - `https://web.hycdn.cn/upload/image/20250627/11089188b640e44fe3130f43e74426a3.png`, PNG 1920 x 1080.
    - `https://web.hycdn.cn/upload/image/20250627/4c3418f41a8c16fa968d63dc25436e48.png`, PNG 1920 x 1080, RGBA.
  - `https://web.hycdn.cn/favicon.ico` is official CDN favicon, verified as ICO containing 64 x 64 and 32 x 32 variants. It is too small for Starward selector/card use compared with store artwork.

### Recommended Local Assets

- `src/Starward/Assets/Image/icon_arknights.jpg`
  - Preferred source: Apple `artworkUrl512` above.
  - Use for pinned/current game selector icon via `GameBizToIcon(GameBiz.arknights)`.
  - Reason: square, high enough resolution, official seller metadata, follows existing `icon_<game>.jpg` naming.
- `src/Starward/Assets/Image/logo_arknights.png`
  - Preferred source: render the official homepage embedded `svg_def-title_arknights` path to transparent PNG.
  - Use for selector card logo fallback if code supports a local Arknights `LogoUrl`.
  - Reason: official title art exists on the first-party page, but not as a standalone image.
- `src/Starward/Assets/Image/thumbnail_arknights.jpg`
  - Preferred source: TapTap banner `a48eed.../_tap_banner.jpg`, or an official-site 1277 x 749 news/banner image if the implementation intentionally wants current event art.
  - Use for selector display card thumbnail fallback.
  - Reason: broad store-listing banner is less event-specific than current homepage news banners.
- `src/Starward/Assets/Image/bg_arknights.png`
  - Preferred source: official CDN 1920 x 1080 theme/activity cover, such as `11089188b640e44fe3130f43e74426a3.png`.
  - Use for launcher fallback background when no downloaded/custom background exists.
  - Reason: first-party CDN, 16:9, already recorded in official page data. Caveat: it is content-specific art, not a neutral base-game background.

### Adopted Assets

- `src/Starward/Assets/Image/icon_arknights.jpg`
  - Source: Apple `artworkUrl512`.
  - Verified locally as JPEG 512 x 512.
- `src/Starward/Assets/Image/thumbnail_arknights.jpg`
  - Source: TapTap store banner `a48eed3455c85cdb6c7d622844c0a0a8.jpg/_tap_banner.jpg`.
  - Verified locally as JPEG 1080 x 608.
- `src/Starward/Assets/Image/bg_arknights.png`
  - Source: Hypergryph official CDN `11089188b640e44fe3130f43e74426a3.png`.
  - Verified locally as PNG 1920 x 1080.

### Related Specs

- `.pi/project/spec/frontend/index.md` - WinUI/XAML frontend guidance entry point.
- `.pi/project/spec/frontend/directory-structure.md` - assets and UI changes should stay under existing `src/Starward` organization.
- `.pi/project/spec/frontend/quality.md` - visual/UI changes should be validated with the closest practical .NET build and, when possible, manual UI exercise.
- `.pi/project/spec/frontend/type-safety.md` - Arknights selector entries may have `GameInfo = null`; XAML/templates must bind through safe fallback properties, and placeholder images are only acceptable when no verified artwork exists (`.pi/project/spec/frontend/type-safety.md:108`).
- `.pi/project/spec/shared/index.md` - repository-wide C#/.NET guidance.

## Caveats / Not Found

- No explicit permissive license or redistribution grant was found on the official website, Apple listing, TapTap listing, or CDN asset responses. These assets are official/authoritative for source provenance, but redistribution in the application should be treated as a product/legal decision.
- No standalone official downloadable Arknights title/logo PNG was found. The official homepage embeds SVG path definitions for the title and Rhodes Island logo; rendering those to a local asset is possible but should be documented as a conversion from first-party page art.
- Official homepage banners and `themeActivityData` covers are promotional/event/mode-specific. They are high-quality first-party art, but they may not be ideal as timeless fallback backgrounds.
- The current Trellis session reported no active task via `task.py current --source`; this file was written to the explicitly requested task directory `.pi/project/tasks/05-02-add-arknights-images-icons/research/`.
