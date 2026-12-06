# Skland Profile Contracts

> Starward 的森空岛个人数据页使用已实测的森空岛扫码/OAuth 与签名请求链路。该契约证明明日方舟官服/B 服角色练度读取，以及终末地 CN/B 服账号卡片详情读取；不证明签到、论坛、养成计算、国际服或长期登录态能力。

## Scenario: Skland Arknights CN Profile MVP

### 1. Scope / Trigger

- Trigger: code touches `src/Starward.Core/Skland`, `src/Starward/Features/Skland`, `SklandPage`, or Starward 主导航中“森空岛”入口。
- Trigger: code changes 森空岛扫码登录、OAuth grant、`generate_cred_by_code`、`game/player/binding`、`game/player/info`、绑定渠道选择、请求签名、凭据缓存或日志行为。
- This is a cross-layer contract: WinUI page -> feature service -> Core HTTP client -> Skland official API -> transient in-memory data -> UI display.

### 2. Signatures

Core client boundary:

```csharp
public sealed class SklandClient
{
    public Task<string> CreateScanAsync(CancellationToken cancellationToken = default);
    public Task<string?> GetScanCodeAsync(string scanId, CancellationToken cancellationToken = default);
    public Task<string> GetTokenByScanCodeAsync(string scanCode, CancellationToken cancellationToken = default);
    public Task<string> GetGrantCodeAsync(string oauthToken, CancellationToken cancellationToken = default);
    public Task<SklandCredential> GenerateCredentialByCodeAsync(string grantCode, CancellationToken cancellationToken = default);
    public Task<SklandBindingData> GetBindingAsync(SklandCredential credential, CancellationToken cancellationToken = default);
    public Task<SklandPlayerInfo> GetPlayerInfoAsync(SklandCredential credential, string uid, CancellationToken cancellationToken = default);
    public Task<SklandCardsData> GetCardsAsync(SklandCredential credential, CancellationToken cancellationToken = default);
    public Task<string> GetUserIdAsync(SklandCredential credential, CancellationToken cancellationToken = default);
    public Task<SklandEndfieldCard> GetEndfieldCardAsync(SklandCredential credential, string roleId, string serverId, string userId, CancellationToken cancellationToken = default);
}
```

Feature service boundary:

```csharp
internal sealed class SklandService
{
    public Task<string> CreateLoginScanUrlAsync(CancellationToken cancellationToken = default);
    public Task<SklandLoginResult> CompleteLoginAsync(GameBiz gameBiz, string scanUrl, IProgress<string>? progress = null, CancellationToken cancellationToken = default);
    public Task<SklandLoginResult> RefreshPlayerInfoAsync(SklandLoginResult current, CancellationToken cancellationToken = default);
}
```

Verified endpoints:

```text
POST https://as.hypergryph.com/general/v1/gen_scan/login
GET  https://as.hypergryph.com/general/v1/scan_status?scanId={scanId}
POST https://as.hypergryph.com/user/auth/v1/token_by_scan_code
POST https://as.hypergryph.com/user/oauth2/v2/grant
POST https://zonai.skland.com/api/v1/user/auth/generate_cred_by_code
GET  https://zonai.skland.com/api/v1/game/player/binding
GET  https://zonai.skland.com/api/v1/game/player/info?uid={uid}
```

### 3. Contracts

#### Login / credential flow

```text
gen_scan/login { appCode: "4ca99fa6b56cc2ba" }
  -> data.scanId
hypergryph://scan_login?scanId={scanId}
  -> user scans in Skland App
scan_status?scanId={scanId}
  -> data.scanCode when confirmed
token_by_scan_code { scanCode }
  -> data.token (OAuth token)
oauth2/v2/grant { appCode: "4ca99fa6b56cc2ba", token, type: 0 }
  -> data.code
generate_cred_by_code { code, kind: 1 }
  -> data.cred + data.token
```

2026-06-03 minimal probe verified both `api/v1/user/auth/generate_cred_by_code` and `web/v1/user/auth/generate_cred_by_code` can return usable `cred/token`. Starward MVP must use the single `api/v1` endpoint only; do not implement silent `web/v1` fallback unless a new task revalidates and documents the behavior.

#### Signed request headers

Use the verified Android empty-field profile:

| Header | Value |
| --- | --- |
| `User-Agent` | `Skland/1.32.1 (com.hypergryph.skland; build:103201004; Android 33; ) Okhttp/4.11.0` |
| `cred` | transient `SklandCredential.Cred` |
| `sign` | generated per request |
| `timestamp` | Unix seconds |
| `platform` | empty string |
| `dId` | empty string |
| `vName` | empty string |
| `Accept-Encoding` | `gzip` |
| `Connection` | `close` |

Signature:

```text
headerJson = {"platform":"","timestamp":"<ts>","dId":"","vName":""}
secret = path + queryOrBody + timestamp + headerJson
hex = HMAC-SHA256(key = credential.token, message = secret).hexLower()
sign = MD5(hex).hexLower()
```

For `GET /api/v1/game/player/info?uid={uid}`, `path` is `/api/v1/game/player/info` and `queryOrBody` is `uid={escapedUid}`.

#### Player info MVP fields

`/game/player/info?uid=` must provide:

- `data.status.uid`, `name`, `level`, optional `avatar`, optional `registerTs`;
- `data.chars[]` with `charId`, `skinId`, `level`, `evolvePhase`, `potentialRank`, `mainSkillLvl`, `skills[]`, `equip[]`, `favorPercent`, `defaultSkillId`, `defaultEquipId`;
- `data.chars[].skills[].id`, `specializeLevel`;
- `data.chars[].equip[].id`, `level`, `locked`;
- `data.charInfoMap` for display name, rarity, profession;
- `data.equipmentInfoMap` for module name/type display.

### 4. Validation & Error Matrix

| Condition | Behavior |
| --- | --- |
| Selected `GameBiz` is not `arknights_cn`, `arknights_bilibili`, `endfield_cn`, or `endfield_bilibili` | Do not expose `SklandPage`; local page guard redirects to launcher or shows unsupported state |
| `scan_status` is not success yet | Continue polling until timeout/cancellation; do not log `scanId` or `scanCode` |
| Scan timeout/cancel | Cancel linked token and clear transient values |
| OAuth token/code/cred missing | Throw/surface controlled login failure; do not print raw response or token |
| `generate_cred_by_code` API fails | Surface controlled failure; do not try unverified fallback endpoint silently |
| Binding list has no `appCode == "arknights"` UID for the active supported channel | Show no supported binding; do not request player info |
| Active `GameBiz` is `arknights_cn` | Choose only binding entries with `channelMasterId == "1"`; prefer `defaultUid` only inside that channel |
| Active `GameBiz` is `arknights_bilibili` | Choose only binding entries with `channelMasterId == "2"`; prefer `defaultUid` only inside that channel |
| Binding list has only a different Arknights channel | Show no supported binding; do not silently switch channels |
| player info API code is non-zero | Surface controlled error; log only API name/status/error message without sensitive headers |
| Page unloads during login/refresh | Cancel pending request and do not update unloaded page state |
| Token/cred/sign/scan URL appears in log/config/database/export/clipboard | Security bug; remove before release |
| Endpoint starts requiring real device fingerprint/device secret | Stop implementation and update PRD/design; do not implement device-profile bypass |

### 5. Good/Base/Bad Cases

- Good: `arknights_cn`, `arknights_bilibili`, `endfield_cn`, and `endfield_bilibili` show a “森空岛” navigation item, open `SklandPage`, pass the active `GameBiz` into binding selection, and keep credentials in memory only.
- Good: `arknights_bilibili` remains selectable and maps only to `channelMasterId == "2"`; `arknights_global` remains a known compatibility identity but is absent from selector and auto-search availability.
- Good: Arknights profile mode displays role training from `/game/player/info` + `/game/player/card` data; Endfield profile mode displays account/card detail from `/web/v1/game/endfield/card/detail`.
- Good: signed requests use `api/v1` credential endpoint and Android empty `platform/dId/vName` profile verified on 2026-06-03.
- Good: refresh reuses in-memory credential only for the current page session; closing/unloading the page cancels requests and clears references.
- Base: `arknights_global` and `endfield_global` keep their existing pages and do not show “森空岛”.
- Bad: storing Skland OAuth token, `cred`, credential `token`, `sign`, raw scan URL, Cookie, real device ID, or device secret in `AppConfig`, SQLite, logs, export, screenshots, or clipboard.
- Bad: adding `web/v1` fallback, `/auth/refresh`, `/game/cultivate/*`, 签到, forum, or international-server support as hidden side effects of the profile page.
- Bad: calling device-profile services such as `fp-it.portal101.cn` or bundling device-fingerprint blobs to satisfy signing.

### 6. Tests Required

- Build/compile: `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore`.
- Contract tests: `dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore`.
- Capability gate assertions:
  - `GameBiz.arknights_cn`, `GameBiz.arknights_bilibili`, `GameBiz.endfield_cn`, and `GameBiz.endfield_bilibili` include `SklandPage`.
  - `arknights_global` and `endfield_global` do not include `SklandPage`.
  - `arknights_global` remains known for compatibility but is excluded from `AllGameBizs`, selector family defaults, and Hypergryph auto-search candidates; `arknights_bilibili` remains selectable.
  - `SklandPage.LoginAsync` passes `CurrentGameBiz` into `SklandService.CompleteLoginAsync`.
  - `SklandService.PickArknightsBinding` maps `arknights_cn` to `channelMasterId == "1"` and `arknights_bilibili` to `channelMasterId == "2"`.
  - `SklandService.PickEndfieldBinding` selects `appCode == "endfield"` and rejects missing role metadata.
  - `SklandClient.GetEndfieldCardAsync` uses the existing signed request path and nested `data.detail` response model.
  - `MainView` maps `NavigationViewItem_Skland` through the central `SupportedPages` gate.
- Sensitive data searches:
  ```powershell
  rg "cred|token_by_scan_code|generate_cred|scanCode|sign|dId" "src/Starward" "src/Starward.Core"
  rg "Log.*cred|Log.*token|Log.*sign|logger.*cred|logger.*token|logger.*sign" "src/Starward" "src/Starward.Core"
  rg "Clipboard|SetContent|auth/refresh|web/v1|deviceprofile|portal101|fp-it" "src/Starward/Features/Skland" "src/Starward.Core/Skland"
  ```
- Manual live validation with a real account:
  - scan QR;
  - cancel QR;
  - successful login;
  - refresh;
  - unload during login/refresh;
  - no token/cred/sign in logs;
  - player info displays roles, filters, and details.

### Scenario: Skland Endfield Card Detail MVP

### 1. Scope / Trigger

- Trigger: code enables `SklandPage` for `GameBiz.endfield_cn` or `GameBiz.endfield_bilibili`, changes Endfield Skland binding selection, or adds Endfield card-detail display.
- Trigger: code changes `SklandEndfield*` models, `SklandClient.GetEndfieldCardAsync`, or `SklandService` mapping between Endfield card data and page state.
- This is a cross-layer contract: shared Skland scan/login credential -> Endfield app binding -> signed Endfield card-detail API -> game-specific UI sections.
- MVP excludes Endfield sign-in, attendance, gacha history, Global, persistent credentials, and duplicate signing/authentication paths.

### 2. Signatures

```csharp
public Task<SklandEndfieldCard> GetEndfieldCardAsync(
    SklandCredential credential,
    string roleId,
    string serverId,
    string userId,
    CancellationToken cancellationToken = default);
```

```csharp
public sealed class SklandEndfieldCardData
{
    public SklandEndfieldCard? Detail { get; set; }
}
```

Endfield display projection boundary:

```csharp
public List<SklandGameDataRecord> EndfieldBuildingRecords =>
    IsEndfield ? CreateEndfieldBuildingRecords() : [];

public List<SklandGameDataSection> GameDataSections =>
    IsEndfield ? CreateEndfieldGameDataSections() : CreateArknightsGameDataSections();
```

Endfield page-state boundary:

```csharp
private void ApplyVisualFoundation();

private void NavigationView_Skland_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args);
private void SelectEndfieldModule(string? module);

private void ApplySectionVisibility();
private void RefreshEndfieldModuleRecords();
```

Verified Endfield endpoint:

```text
GET https://zonai.skland.com/web/v1/game/endfield/card/detail?roleId={roleId}&serverId={serverId}&userId={userId}
```

The API response stores the useful card under `data.detail`; missing `detail` is an error, not an empty profile.

### 3. Contracts

#### Endfield binding selection

```text
/api/v1/game/player/binding
  -> appCode == "endfield"
  -> bindingList[] where !isDelete and uid is non-empty
  -> defaultRole if it contains roleId + serverId
  -> else roles[] first default/non-empty roleId + serverId
```

`SklandService.CompleteLoginAsync(GameBiz gameBiz, ...)` must branch only after the shared scan/OAuth/grant/credential/binding steps. Endfield selection must not inspect Arknights app bindings or channel master IDs, and Arknights selection must not fall back to Endfield bindings.

#### Endfield card display fields

Minimum accepted fields are nullable/default-safe because the schema is externally discovered. Fields with unverified or mixed JSON shapes must remain loose at the Core model boundary and be parsed in `SklandService` display helpers, not as required strong DTOs that can fail the entire login:

- `achieve.achieveMedals` must be `List<JsonElement>`; parse `achievementData` only when an item is an object.
- `achieve.display` must be `JsonElement?`; the live object shape can include numeric `type` plus string `achieveMedalId`, so `Dictionary<string, string>` is invalid.
- `spaceShip.rooms[].chars` must be `List<JsonElement>`; the room payload is not stable enough to require a room-character DTO.
- `domain.levels[].*Count` must accept either `{ count, total }` objects or scalar numeric/string counts; parse with a tolerant helper before display.

Minimum display fields:

- `base`: `serverName`, `roleId`, `name`, `createTime`, `lastLoginTime`, `level`, `worldLevel`, `mainMission`, `charNum`, `weaponNum`, `docNum`;
- `chars[]`: character id/name/rarity/profession/property, level, evolve phase, potential, skills, weapon, equipment/tactical item summaries;
- realtime/progression sections: `dungeon`, `dailyMission`, `weeklyMission`, `bpSystem`, plus `domain.collections[].blackboxCount` / `domain.levels[].blackboxCount` for `蚀像寻遗` progress;
- regional sections: `domain.settlements`, `domain.moneyMgr`, and `domain.levels[]` with `puzzleCount`, `trchestCount`, `equipTrchestCount`, `pieceCount`, `blackboxCount` as `{ count, total }` pairs;
- achievement/ship sections: `achieve.count`, `achieve.display`, `achieve.achieveMedals[].achievementData`, and `spaceShip.rooms[]`.

UI wording follows each game's concepts and the official module vocabulary: Endfield uses `角色档案`、`协议者`、`实时数据`、`光荣之路`、`地区建设`、`地区探索`、`影拓丰碑`、`帝江号`; Arknights retains `我的干员`、`理智` and `基建数据`. The 2026-10-29 Starward-consistency redesign presents plain section headings and trims legacy bracket/prefix decoration in page display bindings. `saveTime` may remain modelled for schema completeness, but it must not be surfaced as a realtime stat unless a future product requirement explicitly asks for it.

#### Endfield desktop presentation boundary

- `SklandPage` remains the shared page and branches its visual path only for `GameBiz.endfield_cn` and `GameBiz.endfield_bilibili`.
- Endfield mode uses the normal Starward page background and native adaptive `NavigationView` for module selection. Arknights hides the pane and pane toggle and keeps its overview/realtime/building/game-data/character flow.
- The navigation owns only page-local selection state. Invoking a module updates bound visibility/projection collections without issuing another Skland request; the selected item is synchronized from `SelectedEndfieldModule`.
- Both game modes share local `SklandSectionCardStyle`, stat and character templates. Visual conventions and dimensions have one authority in [Skland Page Consistency](../frontend/css-design.md#skland-page-consistency); industrial-only style keys and per-game visual state were removed by the 2026-10-29 redesign.
- Endfield account collection stats remain visible in overview; regional fund count/limit, existing exploration count/total captions, achievement totals, room avatars and character details continue consuming the same service records. Monument category selection uses `SelectedEndfieldMonumentCategory` as its ComboBox/filter state.
- `SklandService` owns conversion from loose Endfield API models into `SklandStatItem`, `SklandGameDataSection`, and `SklandGameDataRecord`. XAML code-behind owns selection, visibility, filtering, and collection replacement only.
- The Endfield detail modules are: overview, characters, realtime data, Glory Road, regional construction, regional exploration, Shadow Monument, and Dijiang ship.
- Character search/sort/filter uses the existing `FilteredCharacters` path in both game modes; Endfield adds portrait presentation and an explicit empty result state.
- Missing optional Endfield module data must produce an empty collection or visible placeholder such as `-`/`暂无建设节点`. It must not fail an otherwise valid login.
- Progress values use `count/total` when a positive total is available and use the current count alone when the API provides only a scalar.

### 4. Validation & Error Matrix

| Condition | Behavior |
| --- | --- |
| `GameBiz` is `endfield_cn` or `endfield_bilibili` | `GameFeatureConfig` includes `SklandPage`; `SklandPage.IsSklandSupported` returns true |
| `GameBiz` is `endfield_global` | Do not include or expose `SklandPage` |
| Binding response lacks `appCode == "endfield"` | Show `森空岛账号未绑定终末地角色。` and restore login state |
| Endfield binding lacks non-deleted UID or role with `roleId` + `serverId` | Show `终末地角色信息不完整，请在森空岛 App 中确认绑定后重试。` |
| `roleId`, `serverId`, or Skland `userId` is empty before card call | Throw controlled argument/invalid-operation error; do not send malformed signed request |
| `data.detail` is missing from card-detail response | Throw `Skland Endfield card detail is empty.` |
| Refreshing an Endfield result | Reuse current session credential + selected role + userId and call `GetEndfieldCardAsync` |
| Optional achievement, regional, settlement, or room data is empty | Keep the loaded profile and show an empty collection or module placeholder |
| Achievement/display/room entry has an unknown loose JSON shape | Ignore only the unsupported entry or field; preserve the remaining profile |
| Region progress is an object, scalar number, or numeric string | Parse the known count/total values and format a stable display value |
| Active game changes from Endfield to Arknights | Reset Endfield module selection, collapse Endfield-only visuals, and restore the existing Arknights sections/style |
| Endfield module is selected before profile data exists | Keep the shell responsive and show the module's empty/loading state without a network call |
| Endfield sign-in/attendance/gacha/global support is requested inside this MVP | Reject as out of scope and create/update a separate design before implementation |

### 5. Good/Base/Bad Cases

- Good: Endfield CN/Bilibili use the same QR login, OAuth grant, credential generation, binding fetch, and signed header helper as Arknights.
- Good: Endfield role selection uses `appCode == "endfield"`, validates `roleId/serverId`, and calls only the card-detail endpoint for MVP.
- Good: card-detail response mapping keeps Endfield character/progression concepts separate from Arknights `SklandPlayerInfo` semantics while sharing the page shell.
- Good: Endfield page-local module selection switches bound detail collections and visibility while the current `SklandLoginResult` remains the single loaded data source.
- Good: domain, achievement, exploration, monument, and ship records are projected in `SklandService`; XAML consumes stable display records.
- Base: user has no Endfield binding; the page shows a clear localized message and allows login retry.
- Base: optional Endfield data is absent or partially shaped; the available modules remain usable and missing values stay explicit.
- Bad: adding a second HMAC/signing implementation for Endfield, silently falling back to Arknights bindings, or exposing `endfield_global`.
- Bad: adding Endfield attendance (`/attendance`) or gacha webview token flow inside the Skland profile task.
- Bad: parsing `JsonElement` payloads inside XAML event handlers or duplicating Endfield API-to-display mapping in `SklandPage.xaml.cs`.
- Bad: exposing Endfield-only module navigation or module visibility rules in Arknights mode. Shared Starward card/character styles apply to both game modes.

### 6. Tests Required

- Compile check: `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore`.
- Contract tests: `dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore`.
- Contract assertions:
  - Endfield CN/Bilibili include `SklandPage`; Endfield Global does not.
  - `SklandPage.IsSklandSupported` matches feature config.
  - `SklandService.PickEndfieldBinding` searches `appCode == "endfield"` and rejects missing roles.
  - `SklandClient.GetEndfieldCardAsync` exists and uses the existing signed GET helper with `SklandEndfieldCardData`.
  - A mocked Endfield card-detail payload deserializes when `achieve.display` is `{ "type": 1, "achieveMedalId": "..." }`, `spaceShip.rooms[].chars` contains loose entries, and `domain.levels[].*Count` mixes object and scalar count shapes.
  - Endfield realtime stats include `蚀像寻遗` progress and do not include `最后存档`.
  - Endfield section titles/modules include `地区建设`, `地区探索`, `光荣之路`, `影拓丰碑`, and `帝江号`; the XAML heading is bound through page state rather than hard-coding Arknights `游戏数据` for every game.
  - Both modes resolve local `SklandSectionCardStyle` and shared character/stat templates. Endfield uses native `NavigationView` with page-local selected-module visibility; Arknights hides its pane and pane toggle.
  - Historical ContractTests assertions for industrial style keys and display strings remain unsynchronized as of 2026-10-29. They were read only; this redesign authorization covers compile/static review, while test edits/execution require separate authorization.
  - `SelectEndfieldModule` changes page-local state and refreshes display collections without calling `SklandClient`.
  - Endfield service projections tolerate missing domains, settlements, achievements, room characters, and mixed exploration count shapes.
  - Source does not introduce Endfield sign-in, attendance, gacha, Global support, or duplicate signing.
- Manual UI smoke:
  - Endfield CN/Bilibili renders overview, characters, realtime, Glory Road, regional construction, regional exploration, Shadow Monument, and Dijiang modules.
  - Arknights retains its established overview, filters, realtime, building, game-data, and character behavior.
  - Login, refresh, error, empty-character, and missing-module states remain readable.
  - Wide and narrow supported window sizes keep the master/detail content usable without incoherent overlap.

### 7. Wrong vs Correct

#### Wrong: strict DTOs for partially verified Endfield card fields

```csharp
public sealed class SklandEndfieldAchieve
{
    public List<SklandEndfieldAchieveMedal> AchieveMedals { get; set; } = [];
    public Dictionary<string, string> Display { get; set; } = [];
}
```

#### Correct: loose Core model plus tolerant service parsing

```csharp
public sealed class SklandEndfieldAchieve
{
    public List<JsonElement> AchieveMedals { get; set; } = [];
    public JsonElement? Display { get; set; }
}

// SklandService reads only the object/string shapes it knows how to display.
```

#### Wrong: second auth/signing path or hidden Global enablement

```csharp
if (gameBiz == GameBiz.endfield_global)
{
    headers = EndfieldCustomSigner.Sign(...);
    return await GetEndfieldCardAsync(...);
}
```

#### Correct: shared Skland credential/signing and verified domestic scope

```csharp
if (gameBiz.Value is GameBiz.endfield_cn or GameBiz.endfield_bilibili)
{
    EndfieldBindingSelection selection = PickEndfieldBinding(binding, gameBiz);
    SklandEndfieldCard card = await _client.GetEndfieldCardAsync(
        credential,
        selection.RoleId,
        selection.ServerId,
        userId,
        cancellationToken);
}
```

#### Wrong: API projection duplicated in page event handlers

```csharp
private void Button_EndfieldBuilding_Click(...)
{
    foreach (SklandEndfieldDomain domain in _currentResult.EndfieldCard.Domain)
    {
        EndfieldBuildingRecords.Add(ParseDomainJsonForCard(domain));
    }
}
```

#### Correct: service projection plus page-local selection

```csharp
// SklandService owns API-to-display projection.
public List<SklandGameDataRecord> EndfieldBuildingRecords =>
    IsEndfield ? CreateEndfieldBuildingRecords() : [];

// SklandPage only selects and binds the projected module.
private void SelectEndfieldModule(string? module)
{
    SelectedEndfieldModule = module;
    RefreshEndfieldModuleRecords();
    ApplySectionVisibility();
}
```

#### Wrong: silent fallback and device fingerprinting

```csharp
try
{
    credential = await GenerateCredentialAsync("api/v1", code);
}
catch
{
    credential = await GenerateCredentialAsync("web/v1", code);
}
headers["dId"] = await DeviceProfileService.GetRealDeviceIdAsync();
```

#### Correct: single verified endpoint and empty dId

```csharp
SklandCredential credential = await GenerateCredentialByCodeAsync(code, cancellationToken);
SklandBindingCharacter binding = PickArknightsBinding(bindingData, CurrentGameBiz);
// Signed headers use platform="", dId="", vName="" and the verified Android UA.
SklandPlayerInfo info = await GetPlayerInfoAsync(credential, binding.Uid!, cancellationToken);
```

#### Wrong: leaking scan URL or credential

```csharp
_logger.LogInformation("Skland login {ScanUrl} {Cred} {Token}", scanUrl, credential.Cred, credential.Token);
Clipboard.SetContent(scanUrlPackage);
```

#### Correct: non-sensitive diagnostics only

```csharp
_logger.LogWarning(ex, "Refresh Skland player info failed for uid {Uid}.", RedactUid(uid));
```
