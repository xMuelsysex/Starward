# Design: Arknights Gacha Operator Avatars

## Confirmed Decisions

- Use online decoded public assets, not local official PC-client AssetBundle extraction.
- Support only `GameBiz.arknights_cn` / simplified Chinese Account Center gacha records in this task.
- Use `yuanyan3060/ArknightsGameResource` as the only metadata and avatar source.
- Do not add fallback mirrors in this task; fetch failure keeps old metadata/text-only display.
- Show the same resolved operator avatar in the right-side Arknights item-stat card, above the operator name.

## Data Source

Metadata:

- `https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/gamedata/excel/character_table.json`

Images:

- `https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/avatar/{CharId}.png`

The metadata flow is:

`charName` from gacha API + `RankType` -> `character_table` candidate rows -> best `CharId` by `Name + Rarity + Priority` -> PNG URL.

Verified examples:

- `阿米娅` -> `char_002_amiya` -> `avatar/char_002_amiya.png`
- `陈` -> `char_010_chen` -> `avatar/char_010_chen.png`
- `维什戴尔` -> `char_1035_wisdel` -> `avatar/char_1035_wisdel.png`
- `可露希尔` -> `char_4228_closur` -> `avatar/char_4228_closur.png`

`character_table.rarity` from this source is zero-based. Store display rarity as `rarity + 1` so it matches `ArknightsGachaItem.RankType`.

## Candidate Priority

Save all metadata candidates, then choose a single best display candidate at query time.

Priority rules:

- `0`: `char_` id, `profession` is not `TRAP`/`TOKEN`, and `isNotObtainable` is false.
- `1`: `char_` id, `profession` is not `TRAP`/`TOKEN`, but the row is not obtainable.
- `2`: `token_` id or `profession == TOKEN`.
- `3`: `trap_` id or `profession == TRAP`.
- `9`: unknown fallback.

The SQL projection must never duplicate gacha rows. For every `(Name, Rarity)`, choose one candidate ordered by `Priority, CharId`.

## Database

Add an additive migration after current Arknights gacha tables:

`ArknightsGachaInfo`

- `CharId TEXT NOT NULL PRIMARY KEY`
- `Name TEXT NOT NULL`
- `Icon TEXT NOT NULL`
- `Rarity INTEGER NOT NULL`
- `Priority INTEGER NOT NULL`

Indexes:

- `IX_ArknightsGachaInfo_Name_Rarity_Priority`
- `IX_ArknightsGachaInfo_CharId`

Keep `ArknightsGachaItem.ItemId` as the existing stable name hash. Do not migrate it to `CharId`.

## Refresh Flow

- `ArknightsGachaInfo` empty: fetch immediately.
- Existing metadata: refresh only when last successful refresh is at least 7 days old.
- On successful fetch/parse: replace the table transactionally (`DELETE` then full insert), then update the KVT timestamp.
- On fetch/parse/write failure: preserve old metadata and let the existing wiki-update caller log/fallback.

## Service Projection

- Implement `ArknightsGachaService.UpdateGachaInfoAsync` using the Arknights client metadata method.
- Update `GetGachaLogItemEx` to populate `GachaLogItemEx.Icon` via a left correlated lookup:
  - match `info.Name = item.Name`
  - match `info.Rarity = item.RankType`
  - order by `info.Priority, info.CharId`
  - take one `Icon`

## UI

The existing `GachaStatsCard` out-record rows already have a left `CachedImage` slot for `Icon`. Arknights should use the same slot by populating `Icon`.

The right-side Arknights item-stat grid also uses `GachaLogItemEx.Icon`. Show a small square operator avatar centered above the operator name, with rarity/count text below the name. This is a UI-only reuse of the same projected icon metadata; do not add another metadata table or query path.

Missing icons:

- Leave `Icon` empty.
- The existing fixed image column remains as a blank alignment placeholder.
- Operator name, rarity text, pity, and pool grouping remain visible.

## Failure Handling

- If metadata fetch fails, keep old metadata and existing text-only display.
- If an operator cannot be mapped, keep `Icon` empty.
- If an image URL 404s or fails to load, UI remains readable with a blank left slot.

## Deferred

- Local official AB extraction.
- Owned mirror/fallback CDN.
- Non-CN assets and translations.
- Alternate right-side Arknights item-stat layouts beyond the requested avatar-above-name card.
