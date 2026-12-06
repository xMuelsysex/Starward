# Hypergryph and Arknights Memory

## Historical arc

- 2026-04 Trellis tasks planned Arknights as a non-HoYoPlay integration.
- 2026-05 commits/tasks implemented Arknights gacha, package metadata/download, launcher feed, game registry, visual assets, announcement WebView, screenshot support, feature parity research, and capability contracts.
- 2026-06 expanded Hypergryph work to server switching, Endfield, official settings, and Skland.
- 2026-07 completed the Endfield Skland dashboard and closed the Arknights Global selector boundary.

## Source-of-truth files

- `src/Starward.Core/Hypergryph/HypergryphGameRegistry.cs`
- `src/Starward.Core/Hypergryph/HypergryphClient.cs`
- `src/Starward/Features/GameLauncher/HypergryphLauncherContentService.cs`
- `src/Starward/Features/GameLauncher/GameLauncherService.cs`
- `src/Starward/Features/GameSelector/GameSelector.xaml.cs`
- `src/Starward/Features/GameFeatureConfig.cs`
- `.pi/project/spec/backend/external-package-providers.md`
- `.pi/project/spec/backend/hypergryph-launcher-content.md`
- `.pi/project/spec/backend/arknights-gacha-account-center.md`
- `.pi/project/spec/backend/skland-arknights-profile.md`

## Capability matrix principles

- Package management requires official executable package metadata: URL, size, checksum, install/update semantics.
- Presentation content (news, banners, official-site URLs, videos) is not package capability.
- Launcher visual assets are their own capability; use public verified launcher endpoints and MD5 cache validation.
- Repair/predownload require separate official contracts.
- Announcement windows can be separate from launcher feed/news contracts.
- Server switching is local overlay behavior and must remain separate from official package management.

## Arknights-specific memory

- Arknights Global has had presentation/official-site content but no verified Starward package identity; current UI hides it while retaining known compatibility.
- Arknights CN/Bilibili have verified launcher/package identities for supported operations.
- Arknights gacha support evolved through Account Center credential capture, record normalization, avatars, pity rules, Xiaoheihe import, and PRTS rule checks.
- Sensitive account-center tokens/cookies are transient inputs; persist UID/records, not credentials.

## Endfield-specific memory

- Endfield CN/Bilibili support was added through Hypergryph provider patterns rather than a new provider silo.
- Endfield Global has launcher/presentation identity but no package metadata/install proof in several contexts.
- Endfield launcher backgrounds use verified CN/Bilibili launcher `get_main_bg_image` with existing visual asset pipeline.
- Endfield gacha and announcements landed in `c85f2cd`; keep `GameBiz` identity in records/export/import.
- Endfield Skland card detail landed in `31bc40f`, tolerant data sections in `7a4660f`, and the desktop master-detail dashboard in `939ab04`.
- Endfield Skland uses the shared scan/OAuth/credential/signing path. `SklandService` owns loose API-to-display projection; `SklandPage` owns page-local module selection, filtering, visibility, and collection replacement.
- Supported Skland identities are `endfield_cn` and `endfield_bilibili`; Endfield Global remains outside the verified contract.

## Skland-specific memory

See [[2026-06-04 Starward Hypergryph Memory]] for current detailed Skland channel rules.

- Skland role profile support uses scan/OAuth + signed API requests.
- Credentials/signatures/scan URLs are transient and must not be logged or persisted.
- Bilibili support uses `channelMasterId == "2"`; official uses `"1"`.
- The shared page supports Arknights CN/Bilibili and Endfield CN/Bilibili through explicit `GameBiz` branches.
- Endfield card fields with mixed external JSON shapes stay loose in Core models and are parsed into stable display records in `SklandService`.

## Representative commits/tasks

- `cb7cb55` — Arknights gacha support.
- `60f973d` — Hypergryph launcher feed.
- `d12b481` — Hypergryph game registry.
- `95cc2d9` — Hypergryph gacha records by game.
- `bf7701f` — server switching.
- `e756cdb` — incremental patch updates.
- `d8a4e12` — Endfield launcher backgrounds.
- `c85f2cd` — Endfield gacha and announcements.
- `ac8ddf0` — Hypergryph official game settings.
- `fbe348c` — Skland Arknights profile page.
- `31bc40f` — Endfield Skland profile.
- `7a4660f` — Endfield Skland data sections.
- `939ab04` — Endfield Skland dashboard.
- `ef3020f` — Arknights Global selector hiding.

## Future work rule

Every new Hypergryph feature must state which capability it proves and which capabilities it deliberately does not prove.
