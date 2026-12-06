# Validation

## 2026-05-14

### Build

Command:

```powershell
dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -r win-x64 -v:minimal
```

Result:

* Build succeeded.
* Output: `src/Starward/bin/Debug/net10.0-windows10.0.26100.0/win-x64/Starward.dll`
* Warnings remain in unrelated existing areas such as launcher nullable checks, screenshot nullable checks, drive helper nullable checks, and overlay unreachable code.

### Static Credential Safety Check

Search:

```powershell
rg -n "AccountToken|RoleToken|x-account-token|x-role-token|arknights_gacha_uid|SetArknightsGachaUid|GetArknightsGachaUid" "src/Starward" "src/Starward.Core"
```

Result:

* Account token and role token are only held in `ArknightsGachaCredentials`, passed to request headers, captured from WebView requests, or read from manual password boxes.
* Only UID is persisted through `arknights_gacha_uid`.
* No account token or role token database/config persistence path was found.

### Scope Check

Search:

```powershell
rg -n "CurrentGameBiz\\.Game == GameBiz\\.arknights|CurrentGameBiz\\.Game is GameBiz\\.arknights|CurrentGameBiz\\.Value == GameBiz\\.arknights_cn|CurrentGameBiz\\.Value is GameBiz\\.arknights_cn|GameBiz\\.arknights;" "src/Starward/Features/Gacha"
```

Result:

* Arknights gacha UI/service selection in the gacha feature is gated to `GameBiz.arknights_cn`.
* The Arknights gacha service persists its feature identity as `GameBiz.arknights_cn`.

### Category ID Review

The Arknights API category `id` is represented as a string at the API boundary. The implementation uses:

* raw `category.Id` for live API history requests;
* stable integer `category.Value` for local gacha type grouping and SQLite storage;
* database categories only for display/filter reconstruction, not for API calls.

This is acceptable for MVP. If future channel/API work needs non-numeric category round-tripping from storage back into API requests, the category schema should be revisited to store raw API category IDs as text.

## 2026-05-15

### Pagination and Limited Pool Display Fix

Changes reviewed:

* `ArknightsGachaHistoryResult` accepts `hasMore` and `has_more` as nullable bool values, including bool, string, numeric, and null JSON forms.
* Arknights history sync now decides whether to continue with `ShouldFetchNextPage(pageSize)`, falling back to `List.Count >= pageSize` when the API does not return an explicit has-more flag.
* Arknights history sync sends official cursor pagination fields `pos` and `gachaTs`; `pos=0` is treated as a valid cursor.
* The 6-star and 5-star stats lists insert UI-only pool separator rows grouped by `PoolName`; these rows do not affect counts, pity, average, export, or stored records.
* Excel export still resolves original stored Arknights category names through `ArknightsGachaCategory`, so display aggregation does not flatten exported category text.

### Build

Command:

```powershell
dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -r win-x64 -v:minimal -p:OutputPath="D:/github/Starward/artifacts/arknights-gacha-test-4/"
```

Result:

* Build succeeded.
* Output: `D:/github/Starward/artifacts/arknights-gacha-test-4/Starward.exe`
* Warnings remain in unrelated existing areas such as launcher nullable checks, screenshot nullable checks, drive helper nullable checks, and overlay unreachable code.

### Three-Section Display and Full Cursor Sync Fix

Changes reviewed:

* Arknights statistics now expose three display sections: `限定寻访`, `标准寻访`, and `中坚寻访`.
* Official API category IDs remain stored unchanged in SQLite; the three display sections are UI/service projections only.
* Display classification uses stored category names first for `中坚`, category or pool names for `标准`, and falls back to `限定`.
* Limited pool display keeps the existing per-`PoolName` separator rows.
* Arknights sync now walks all available pages for each official category and relies on SQLite primary keys to avoid duplicate stored rows, so a previous first-page-only sync no longer causes later normal syncs to stop at page 1.
* Excel export reads raw stored rows instead of UI-projected rows, preserving original category names in exported files.

Build command:

```powershell
dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 -p:OutputPath="D:/github/Starward/artifacts/arknights-gacha-test-5-x64/"
```

Result:

* Build succeeded.
* Output: `D:/github/Starward/artifacts/arknights-gacha-test-5-x64/Starward.exe`
* Warnings remain in unrelated existing areas such as launcher nullable checks, screenshot nullable checks, drive helper nullable checks, overlay unreachable code, and existing trim warnings.

### Default WebView Sync Entry

Changes reviewed:

* In Arknights CN gacha records, the top `更新记录` split button now defaults to the Hypergryph Account Center WebView flow.
* The manual `x-account-token` / `x-role-token` dialog remains available from the split-button menu as a fallback.
* HoYo-style local WebCache URL extraction remains disabled for Arknights. Existing research found no verified Arknights equivalent to the HoYo game-local `authkey` URL cache contract; Arknights gacha access still depends on Account Center request headers captured from the official page.

Build command:

```powershell
dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 -p:OutputPath="D:/github/Starward/artifacts/arknights-gacha-test-6-x64/"
```

Result:

* Build succeeded.
* Output: `D:/github/Starward/artifacts/arknights-gacha-test-6-x64/Starward.exe`
* Warnings remain in unrelated existing areas.
