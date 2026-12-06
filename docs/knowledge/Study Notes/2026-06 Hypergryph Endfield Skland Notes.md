# 2026-06 Hypergryph Endfield Skland Notes

## Scope

Covers June 2026 commits/tasks through the current worktree.

## Server switching and Google Play Games

Key commit/task:

- `bf7701f feat: support Hypergryph server switching`
- `.pi/project/tasks/archive/2026-06/05-31-google-play-games-multiserver/`

Lessons:

- Server switching is local overlay behavior over an existing install root.
- Google Play Games installer/bootstrapper and emulator/container layout do not prove Windows package install support.
- Do not transform store/bootstrapper evidence into Starward package management.

## Incremental patch updates

Key commit/task:

- `e756cdb feat: support Hypergryph incremental patch updates`
- `.pi/project/tasks/archive/2026-06/06-01-hypergryph-incremental-updates/`

Lessons:

- Pass local version into official `get_latest` for update operations.
- Prefer valid `patch.patches[]`; fallback to full package only when patch is absent/not applicable, not when malformed.
- Validate patch URL/size/MD5 before download planning.

## Endfield integration

Key commits/tasks:

- `d8a4e12 feat: support Endfield launcher backgrounds`
- `c85f2cd feat: support Endfield gacha and announcements`
- `.pi/project/tasks/archive/2026-06/06-02-endfield-background-auto-update/`
- `.pi/project/tasks/archive/2026-06/06-02-endfield-gacha-api-design/`
- `.pi/project/tasks/archive/2026-06/06-03-endfield-announcement-not-showing/`

Lessons:

- Endfield CN/Bilibili can reuse Hypergryph provider architecture when each capability is separately verified.
- Launcher backgrounds use public launcher visual assets, not official-site presentation assets.
- Endfield gacha can reuse Arknights gacha infrastructure only if `GameBiz` remains explicit.
- Announcement WebView bug root cause was WebView2 environment conflict (`WEBVIEW2_USER_DATA_FOLDER` + custom environment), not auth/URL.

## Hypergryph official settings

Key commit/task:

- `ac8ddf0 feat: support Hypergryph official game settings`
- `.pi/project/tasks/archive/2026-06/06-03-hypergryph-official-game-settings/`

Lessons:

- Official-only scope matters: Arknights CN and Endfield CN were verified; Bilibili/global were not enabled by similarity.
- Unity PlayerPrefs registry keys can be edited, but unknown fields in existing settings blobs must be preserved.

## Skland Arknights profile

Key commit/tasks:

- `fbe348c feat: add Skland Arknights profile page`
- `.pi/project/tasks/archive/2026-06/06-03-skland-arknights-profile/`
- `.pi/project/tasks/archive/2026-07/06-04-hide-ak-global-enable-skland-bilibili/`

Lessons:

- Skland profile support is scan/OAuth + signed API + transient session UI.
- `api/v1` credential endpoint is the implemented path; do not add silent `web/v1` fallback.
- Official/Bilibili binding is selected by `channelMasterId`, not by localized channel name.
- Final selector/channel state, committed in `ef3020f` on 2026-07-16:
  - `arknights_cn` Skland uses `channelMasterId == "1"`.
  - `arknights_bilibili` Skland uses `channelMasterId == "2"`.
  - `arknights_global` is hidden but remains known.

## Study takeaway

June 2026 shows the mature provider pattern: do not ask “does this game support X?” Ask “which exact capability has been independently verified for which `GameBiz`, and what must remain disabled?”
