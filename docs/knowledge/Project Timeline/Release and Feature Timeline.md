# Release and Feature Timeline

This is a curated bridge between raw git commits and Trellis tasks. For exhaustive lists, see [[../Sources/Commit Index|Commit Index]] and [[../Sources/Task Index|Task Index]].

## 2026-04 - Trellis and Arknights planning foundation

- Bootstrapped Trellis workflow and Starward-specific specs.
- Cleaned legacy Electron/React template guidance so future tasks target WinUI/.NET reality.
- Planned Arknights as a non-HoYoPlay game family: `GameBiz` identity first, optional/null `GameId`, and explicit capability gates.
- Researched Arknights launcher/install metadata and UI selector exposure.

## 2026-05 - Arknights implementation and Hypergryph platformization

- Visible git history starts at `28bfb08` on 2026-05-09 with update/log/package maintenance.
- `cb7cb55` added Arknights gacha support; later commits expanded operator avatars, account-center record model, Xiaoheihe import normalization, pity rules, and PRTS rule correction.
- Hypergryph launcher feed and game registry were introduced (`60f973d`, `d12b481`) and expanded through contract tasks.
- May tasks researched/implemented Arknights package metadata, download, visual assets, repair/predownload boundaries, announcement WebView, screenshot fallback, and feature parity boundaries.
- `95cc2d9` generalized Hypergryph gacha records by game.

## 2026-06 - Multi-server, Endfield, Skland

- `bf7701f` added Hypergryph server switching; task archive captured Google Play Games limits and overlay-vs-package boundary.
- `e756cdb` added incremental patch updates based on official patch metadata.
- `d8a4e12` enabled Endfield launcher backgrounds for verified CN/Bilibili paths.
- `c85f2cd` added Endfield gacha and announcement support; WebView2 environment conflict was diagnosed and fixed in archived task notes.
- `ac8ddf0` added Hypergryph official game settings for Arknights/Endfield official channels.
- `fbe348c` added Skland Arknights profile page.
- Current uncommitted task hides Arknights Global and opens Skland for Bilibili via `channelMasterId` binding selection.
