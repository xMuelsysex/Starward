# Implementation Plan: Arknights Gacha Operator Avatars

## Checklist

1. Add core model for `ArknightsCharacterInfo` from `yuanyan3060/ArknightsGameResource` `character_table.json`.
2. Add local/core model for `ArknightsGachaInfo` rows with `CharId`, `Name`, `Icon`, `Rarity`, and `Priority`.
3. Add JSON source-generation entry for `Dictionary<string, ArknightsCharacterInfo>`.
4. Add Arknights client method for:
   - `https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/gamedata/excel/character_table.json`
5. Add database migration `Sql_v20` for `ArknightsGachaInfo` and indexes.
6. Implement `ArknightsGachaService.UpdateGachaInfoAsync`:
   - skip if existing metadata was successfully refreshed within 7 days
   - fetch character table when needed
   - build all candidate rows
   - compute display rarity as `character.Rarity + 1`
   - compute priority from `CharId`, `Profession`, and `IsNotObtainable`
   - build icon URL as `.../avatar/{CharId}.png`
   - transactionally replace `ArknightsGachaInfo`
   - record successful refresh timestamp in KVT
7. Update `GetGachaLogItemEx` to populate `Icon` with one best metadata candidate by `Name + RankType`, ordered by `Priority, CharId`.
8. Keep `GachaStatsCard` XAML behavior unchanged; update only the right-side Arknights item-stat card to render `Icon` above the operator name.
9. Validate build.

## Validation Commands

- `dotnet build src/Starward/Starward.csproj -p:Platform=x64`

If restore needs nuget.org explicitly in the local environment, use the same explicit source pattern as the successful build session.

## Manual Validation

- Open Arknights gacha page before metadata refresh: no crash, rows still text-readable.
- Refresh/update metadata path: `ArknightsGachaInfo` gets rows and KVT timestamp updates.
- Open gacha stats: 6★ and 5★ out-record rows show left avatars.
- Open the right-side Arknights item-stat pane: each mapped operator card shows the avatar above the operator name.
- Simulate missing icon by clearing one `Icon`: row keeps blank left slot and aligned text.
- Verify repeated navigation within 7 days does not re-download the 13MB character table.

## Risk Points

- GitHub raw URLs may be unavailable on some networks.
- Third-party repo path changes can break refresh.
- Database migration must be additive and safe for existing users.
- `Name + Rarity` can match multiple rows; projection must choose only one candidate and must not duplicate gacha records.
- `ItemId` strategy should remain compatible with existing imported Arknights records.

## Rollback

The change should be additive:

- If metadata refresh fails, existing Arknights gacha records remain usable.
- If UI icon binding fails, rows remain readable.
- The new table can remain unused without breaking sync/import/export.
