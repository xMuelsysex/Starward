# Arknights Gacha Operator Avatars

## Goal

在明日方舟寻访统计卡片的出货条目左侧显示干员小头像，让它与现有米哈游游戏寻访记录展示保持一致。

## Source Research

This implementation task is split from the research task:

- `.pi/project/tasks/05-15-arknights-in-game-gacha-source/`
- `.pi/project/tasks/05-15-arknights-in-game-gacha-source/research/operator-icon-assets.md`

Confirmed decisions from research:

- Use small `180x180` operator avatars, not portraits.
- First implementation uses third-party decoded public assets.
- Local official PC-client AB extraction is deferred.
- Avatar should appear in the left image slot of gacha out-record rows.
- Missing icons should leave a blank left slot, preserving row alignment.

## Requirements

- Add Arknights operator metadata so gacha records can resolve `Name + RankType` to an avatar URL.
- Fetch metadata from the public CN data source `yuanyan3060/ArknightsGameResource`:
  - `gamedata/excel/character_table.json` for character candidate metadata.
  - `avatar/{CharId}.png` for decoded operator avatars.
- Do not use `skin_table.json` in this task; direct `CharId` avatar URLs are sufficient for gacha row avatars.
- Store metadata candidates in a local database table so existing records can be projected to icons without changing `ArknightsGachaItem.ItemId`.
- Populate `GachaLogItemEx.Icon` for Arknights gacha records and stats, selecting one best candidate by `Name + RankType + Priority`.
- Reuse the existing `GachaStatsCard` layout where possible.
- Keep all failures non-fatal: metadata fetch failure, missing mapping, or missing image must not break the gacha page.
- Do not implement AB extraction in this task.

## Acceptance Criteria

- [ ] Arknights gacha out-record rows show a small avatar at the left when metadata exists.
- [ ] Rows without a resolved icon keep the left image slot blank and remain aligned/readable.
- [ ] Existing Arknights gacha sync/import/export behavior remains compatible.
- [ ] Metadata update stores name/id/icon mapping locally.
- [ ] Existing databases migrate cleanly from the current user version.
- [ ] Build passes.

## Out Of Scope

- Reading gacha credentials or history from local game files.
- Local official PC-client AB extraction.
- Portrait cards or portrait cropping.
- Custom Starward-owned Arknights asset mirror.
- Non-CN Arknights server support.
