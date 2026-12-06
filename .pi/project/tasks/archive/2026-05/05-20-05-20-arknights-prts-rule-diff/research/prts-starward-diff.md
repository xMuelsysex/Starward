# PRTS / 官方寻访规则与 Starward 当前实现差异

## Evidence sources

- PRTS《寻访规则》：https://prts.wiki/w/%E5%AF%BB%E8%AE%BF%E8%A7%84%E5%88%99
- 官方《手游随机抽取类玩法概率公示》：https://ak.hypergryph.com/news/201904370.html
- 官方《部分寻访规则调整说明》：https://ak.hypergryph.com/news/2023033352
- 官方【地生五金】公告：https://ak.hypergryph.com/news/2020012811
- 官方【定向甄选】示例公告：https://ak.hypergryph.com/news/7375
- 官方【联合行动】示例公告：https://ak.hypergryph.com/news/2024021210.html
- 官方【前路回响】示例公告：https://ak.hypergryph.com/news/2023033398.html
- 官方联动/狩猎凯旋示例公告：https://ak.hypergryph.com/news/2023033630.html
- 官方【跨年欢庆·愿景】公告：https://ak.hypergryph.com/news/6281
- 官方【跨年欢庆·中坚】/【新年特别十连】公告：https://ak.hypergryph.com/news/2837
- 官方【归航寻访】公告：https://ak.hypergryph.com/news/6252
- 公开 `gacha_table.json` 扫描：`research/gacha-table-scan.md`

> PRTS 页面声明仅供辅助理解，实际规则以官方原文为准。下面对关键冲突优先采用官方公告。

## Starward current behavior summary

Code reference: `src/Starward/Features/Gacha/ArknightsGachaService.cs`.

- Display classification uses `GetDisplayGachaType(record, pool)`:
  1. matched pool metadata (`GachaPoolId` prefix, then `GachaRuleType`),
  2. `CategoryName` keywords,
  3. `PoolName` keywords,
  4. unknown.
- Current prefix/rule mappings:
  - `NORM` / `SINGLE` / `DOUBLE` and rule `0/5/9` -> standard.
  - `LIMITED` and rule `1` -> limited.
  - `CLASSIC` / `FESCLASSIC` / `CLASSIC_DOUBLE` / `CLASSIC_ATTAIN` and rule `4/6/7/10` -> kernel.
  - `LINKAGE` / `SPECIAL` / `ATTAIN` / `RETURN` and rule `2/3/8/11` -> special.
- 6★ pity currently follows display type, except limited pools are split by concrete `GachaPoolId`/`PoolName`.
  - Standard: all standard display records share one scope.
  - Kernel: all kernel display records share one scope.
  - Special: all special display records share one scope.
  - Limited: each concrete limited pool has its own scope.
- 5★ list still inserts `Lang.GachaStatsCard_Pity` as a row for Arknights, even though Arknights only has first-ten 5★ or above guarantee per new pool rather than cyclic 5★ pity.

## Confirmed differences

### 1. First run of `地生五金` is classified as standard by resource metadata but official rule says limited

- Official evidence: 【地生五金】公告 says “本次活动【地生五金】寻访为【限定寻访】” and “任意两个不同的【限定寻访】中，没有获得6星干员的次数不会合并累积”。
- Public resource evidence: `gacha_table.json` has first run as `NORM_6_0_4`, rule `0`, while rerun is `LIMITED_16_0_1`, rule `1`.
- Starward current behavior: `NORM_6_0_4` maps to standard, so first-run `地生五金` records inherit standard display/export/category inference and standard 6★ pity scope.
- Impact: wrong UI category, wrong derived export `gacha_type`, wrong import category inference, wrong 6★ pity inheritance with standard pools.
- Recommended handling: explicit exception for `GachaPoolId == "NORM_6_0_4"` (and optionally exact `PoolName == "地生五金"` only as fallback) to display limited and use concrete-pool limited pity scope. Add comment explaining public resource vs official rule conflict.

### 2. `定向甄选` is standard by PRTS/official announcements but Starward maps `SPECIAL_*` to special

- PRTS evidence: `定向甄选` is listed under standard寻访分支.
- Official evidence: example公告 says “本次活动【定向甄选】寻访为【标准寻访】”。
- Public resource evidence: all scanned `定向甄选` pools are `SPECIAL_*`, rule `8`.
- Starward current behavior: `SPECIAL_*` and rule `8` map to special.
- Impact: wrong UI category, derived export category, import-inferred category, and likely wrong 6★ pity scope. If treated as special, it also shares with unrelated special pools today.
- Recommended handling: product decision needed because it intentionally overrides `gacha_table.json`. Evidence favors official/PRTS: display as standard and use standard 6★ pity scope, unless an official `定向甄选` announcement explicitly says its 6★ probability count is isolated.

### 3. `LINKAGE_*` / 联动寻访 should not share one special pity scope

- PRTS evidence: 联动寻访没有获得 6★ 的累计次数不会累计到其他任意寻访，结束清零。
- Official evidence: 【砺火成锋】公告 says the same for 狩猎凯旋干员寻访.
- Starward current behavior: `LINKAGE_*` maps to special and shares `SetSixStarPity` with all special display records.
- Impact: different linkage pools and other special pools can contaminate each other's displayed 6★ pity.
- Recommended handling: display may stay special, but 6★ pity scope should be concrete pool key.

### 4. `ATTAIN_*` / 跨年欢庆 should not share one special pity scope

- PRTS/official evidence: 任意两个不同的【跨年欢庆寻访】中，没有获得 6★ 的累计次数不会累计；跨年欢庆不累计/应用到其他任意寻访，互不影响。
- Starward current behavior: `ATTAIN_*` maps to special and shares special pity with `LINKAGE_*`, `SPECIAL_*`, `RETURN_*`.
- Impact: wrong 6★ pity after switching between different cross-year or other special pools.
- Recommended handling: display special; 6★ pity scope concrete pool key.

### 5. `CLASSIC_ATTAIN_*` / 跨年欢庆·中坚 display can be kernel, but pity scope must be isolated

- PRTS/official evidence: 【跨年欢庆·中坚】 uses 中坚范围 / 中坚获取规则, but different pools do not share 6★ counts and do not interact with any other headhunting.
- Starward current behavior: `CLASSIC_ATTAIN_*` maps to kernel and shares kernel 6★ pity with ordinary `CLASSIC_*`, `FESCLASSIC_*`, `CLASSIC_DOUBLE_*`.
- Impact: wrong current 6★ pity for cross-year kernel and ordinary kernel cards.
- Recommended handling: keep display/acquisition as kernel, but use concrete pool key for 6★ pity scope.

### 6. `RETURN_*` / 归航寻访 should not share one special pity scope

- Official evidence: 【十字路口】公告 says different `归航寻访` do not accumulate counts; `归航寻访` does not apply to other headhunting and is mutually independent.
- Starward current behavior: `RETURN_*` maps to special and shares special pity with other special pools.
- Impact: wrong 6★ pity after return pool records mix with linkage/cross-year/special.
- Recommended handling: display special; 6★ pity scope concrete pool key. Add Chinese fallback keyword `归航`.

### 7. Text fallback puts `联合行动` into special, but official says standard

- PRTS evidence: `联合行动` is a standard寻访分支.
- Official evidence: example公告 says “本次活动【联合行动】寻访为【标准寻访】”。
- Starward current behavior: `GetGachaTypeFromText` maps `联合行动` to special.
- Impact: if pool cache does not match and `CategoryName`/`PoolName` contains `联合行动`, fallback display/export/category inference becomes special.
- Recommended handling: move `联合行动` fallback to standard keywords.

### 8. Text fallback lacks `前路回响`, but PRTS/official says standard

- PRTS evidence: `前路回响` is a standard寻访分支.
- Official evidence: example公告 says “本次活动【前路回响】寻访为【标准寻访】”。
- Public resource evidence: scanned `前路回响` pools are `NORM_*`, rule `0`, so matched metadata is already standard.
- Starward current behavior: if metadata is unavailable and only `PoolName == "前路回响"` remains, text fallback returns unknown.
- Recommended handling: add `前路回响` to standard fallback keywords.

### 9. Text fallback lacks `归航`, so cache-miss records can become unknown

- PRTS/official evidence: `归航寻访` is special-like and isolated from all other headhunting.
- Public resource evidence: `RETURN_71_0_1`, rule `11`, pool name `归航寻访`.
- Starward current behavior: with metadata it maps to special; without metadata, `归航寻访` does not match current special fallback keywords unless raw text contains `RETURN`.
- Recommended handling: add `归航` to special fallback keywords.

### 10. Arknights 5★ “Pity” row wording remains semantically misleading

- PRTS evidence: every new pool has only the first-ten guarantee: first 10 pulls include at least one 5★ or above, once per pool.
- Starward current behavior: Arknights cards still insert `Lang.GachaStatsCard_Pity` for 5★ list, which can read as cyclic 5★ pity. A separate `5★首次十连保底：已使用/未使用` text exists, but the generic pity row remains.
- Impact: UI can imply a nonexistent future cyclic 5★ pity.
- Recommended handling: for Arknights only, rename this row to “距上次 5★抽数” or hide/demote it. Avoid changing the shared localization globally because other games use real cyclic 4★/5★ pity.

## Mostly consistent or lower-risk items

- Ordinary standard pools (`NORM_*` except first `地生五金`, `SINGLE_*`, `DOUBLE_*`) sharing 6★ pity is consistent with standard rules.
- Ordinary kernel pools (`CLASSIC_*`, `FESCLASSIC_*`, `CLASSIC_DOUBLE_*`) sharing 6★ pity is consistent with kernel rules.
- `LIMITED_*` concrete-pool 6★ pity isolation is consistent after the previous fix.
- Starward does not implement 150-pull `标准选调` / `定向选调` / `中坚选调` target guarantees. This is not a direct regression if the app only intends to show rarity pity, but it is an unimplemented separate guarantee family.

## Evidence-insufficient / probably out of scope unless samples appear

- `新人特惠寻访` and `新年特别十连寻访` are described by PRTS/official rules, but current scanned public `gacha_table.json` does not contain obvious pools for them. Need Account Center samples before implementing classification/statistics.
- `新年特别十连寻访` official rule says it does not interact with standard pity and guarantees 6★ within 10 pulls. If Account Center records appear later, Starward needs a concrete-pool isolated scope and likely special display.

## Recommended implementation shape if owner approves fixing

- Keep four display categories unless product wants finer UI.
- Introduce runtime-only `PityScopeKey`/helper rather than DB fields:
  - Standard shared key for ordinary standard and approved standard-like pools (`NORM`/`SINGLE`/`DOUBLE`, `SPECIAL_* 定向甄选` if accepted).
  - Kernel shared key for ordinary kernel (`CLASSIC`/`FESCLASSIC`/`CLASSIC_DOUBLE`).
  - Concrete pool key for limited, linkage, attain, classic-attain, return, first `地生五金`, and other isolated specials.
- Separate display classification from 6★ pity scope classification.
- Keep category/export behavior explicitly documented because overriding `SPECIAL_*` for `定向甄选` and `NORM_6_0_4` for `地生五金` intentionally deviates from raw public resource prefixes.
