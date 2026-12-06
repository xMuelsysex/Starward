# Launcher Install Update Memory

## Scope

This memory covers launcher, install/update/repair/predownload, package metadata, background assets, server switching, and RPC package boundaries.

## Source-of-truth files

- `src/Starward/Features/GameLauncher/**`
- `src/Starward/Features/GameInstall/**`
- `src/Starward.RPC/**`
- `src/Starward.Core/HoYoPlay/**`
- `src/Starward.Core/Hypergryph/**`
- `.pi/project/spec/backend/external-package-providers.md`
- `.pi/project/spec/backend/hypergryph-launcher-content.md`

## Durable provider rules

- Package operations require official executable package metadata and checksums.
- Display/news/banner/official-site data must never be upgraded into package management.
- Install/update/repair/predownload are separate capabilities; proving one does not prove the others.
- RPC must reject unsupported or forged package identities before directory creation/download planning.
- Signed package URLs and auth material must not be logged.

## Update rules

- Hypergryph incremental updates use official `patch.patches[]` only when a local version is available and a valid patch matches.
- Missing local version or install flow uses full `pkg.packs[]`.
- Malformed URL/size/MD5 fails planning before download.
- Do not invent binary diff logic.

## Background / visual asset rules

- Launcher visual assets are presentation capability, not install capability.
- For Hypergryph backgrounds, reuse existing URL validation + MD5 verification + cache ID pipeline.
- Do not create a second background downloader/cache just because a provider differs.

## Server switching rules

- Server switching is local overlay over an existing installed root.
- It is not official package management.
- Google Play Games evidence showed emulator/container layout and no stable Windows game root; it must not enable Starward package operations.

## WebView2 announcement lessons

- `WEBVIEW2_USER_DATA_FOLDER` can override/affect WebView2 environment behavior process-wide.
- Avoid mixing a default WebView2 instance with a second custom `CoreWebView2Environment` pointing to incompatible options/user data in the same flow.
- For the Endfield/Arknights announcement window issue, root cause was environment conflict, not announcement URL/auth.

## Representative commits/tasks

- `474c740` — launcher project early history.
- `60f973d` — Hypergryph launcher feed.
- `d12b481` — Hypergryph game registry.
- `bf7701f` — Hypergryph server switching.
- `a2f777f` — complete Hypergryph package update pipeline.
- `e756cdb` — incremental patch updates.
- `d8a4e12` — Endfield launcher backgrounds.
- `.pi/project/tasks/archive/2026-06/05-31-google-play-games-multiserver/`
- `.pi/project/tasks/archive/2026-06/06-01-hypergryph-incremental-updates/`

## Future work rule

When adding a new install/update path, write the capability proof first: endpoint, fields, checksum semantics, package layout, rollback behavior, and rejection behavior for unsupported identities.
