# Research: Arknights In-Game Gacha Source Initial Notes

- Date: 2026-05-15
- Scope: local game process, install directory, cache, and logs

## Current Evidence

Starward's HoYo gacha auto-read path depends on game-local Chromium WebCache files containing long gacha URLs with an `authkey`. The known paths are implemented in `GachaLogClient.GetGachaCacheFilePath` and currently cover:

* `YuanShen_Data/webCaches`
* `GenshinImpact_Data/webCaches`
* `StarRail_Data/webCaches`
* `ZenlessZoneZero_Data/webCaches`

The Arknights Account Center path is different. Existing research found that official gacha history requests require request headers:

* `x-account-token`
* `x-role-token`

The Account Center WebView flow captures these headers from requests made by the official page. This is currently the most reliable and least invasive source.

## Feasibility Assessment

### Confirmed viable

* Hypergryph Account Center WebView request capture.
* Manual credential input fallback for debugging or when WebView capture fails.

### Not yet verified

* Any Arknights game-local file containing a reusable gacha URL.
* Any Arknights game-local WebView cache equivalent to HoYo `webCaches`.
* Any official local API or log that exposes gacha history credentials.

### Rejected unless new evidence appears

* Game process memory scraping.
* HTTPS interception / MITM.
* Client file modification.
* Reading sensitive tokens from undocumented private storage and persisting them.

## Recommended Product Behavior For Now

Keep the current default:

* Top `更新记录` button opens Hypergryph Account Center WebView for Arknights CN.
* Manual token input remains a fallback menu item.
* Do not add automatic "read from running game" behavior until a stable local source is verified.

If a verified source is later found, implement it as:

1. Try local source only when the game is installed/running and the source file is present.
2. Validate that the extracted data can fetch `/user/api/role/info` or gacha categories.
3. If any step fails, fall back to the existing WebView capture flow.
4. Never log or persist extracted token values.

## Needed User Samples If Continuing

If local-source research continues, useful samples would be:

* A redacted listing of the Arknights installation directory.
* Redacted cache/log filenames under the installation directory and user app data directories.
* Any candidate cache/log file with tokens, cookies, UID, phone/email, device IDs, and account IDs removed before sharing.

Do not share raw `x-account-token`, `x-role-token`, cookies, phone numbers, emails, or full account identifiers.
