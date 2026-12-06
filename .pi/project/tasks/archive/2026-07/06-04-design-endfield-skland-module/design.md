# Technical Design: Endfield Skland Module

## Scope

MVP implements an Endfield account/card-detail experience in Starward's existing 森空岛 page area. It does not implement Endfield sign-in or Endfield gacha history in this task.

Initial supported game biz values:

- `GameBiz.endfield_cn`
- `GameBiz.endfield_bilibili`

`GameBiz.endfield_global` remains unsupported for Skland until the project has verified Global-compatible account/API behavior.

## Architecture

### Reuse Existing Layers

- Keep one navigation page: `Starward.Features.Skland.SklandPage`.
- Keep one service entry: `Starward.Features.Skland.SklandService`.
- Extend `Starward.Core.Skland.SklandClient` with Endfield-specific API calls and models.
- Do not create a second Skland authentication/signature implementation.

### Game-specific Presentation Model

The current `SklandLoginResult` is Arknights-shaped: `SklandPlayerInfo`, `SklandCardsData`, collection/realtime/building/game data sections, and `SklandCharacterView`.

Add a small game-specific abstraction instead of forcing Endfield data into Arknights models:

- Option A, preferred: create a common page state model such as `SklandPageResult` with shared fields and game-specific collections.
  - `SklandPageResult.GameBiz`
  - `Credential`
  - `Binding`
  - `OverviewName`, `OverviewLevel`, `OverviewSubtitle`, `RegisterDateText`
  - `OverviewItems`
  - `CollectionStats`
  - `RealtimeStats`
  - `BuildingStats` or generalized `ProgressionStats`
  - `GameDataSections`
  - `ArknightsCharacters` or `EndfieldCharacters`
- Option B: keep `SklandLoginResult` for Arknights and add `EndfieldSklandLoginResult`, then branch in `SklandPage`. This is simpler initially but risks duplicated page-state logic.

Recommendation: use a shared page result with separate typed character lists for Arknights and Endfield, because the page shell is shared but character cards and filters differ.

## Core API Contracts

### Existing Reused Methods

- `CreateScanAsync`
- `GetScanCodeAsync`
- `GetTokenByScanCodeAsync`
- `GetGrantCodeAsync` with Skland app code/type 0
- `GenerateCredentialByCodeAsync`
- `GetBindingAsync`
- signed header creation via existing `CreateSignedHeaders`

### New Endfield Method

```csharp
public Task<SklandEndfieldCard> GetEndfieldCardAsync(
    SklandCredential credential,
    string roleId,
    string serverId,
    string userId,
    CancellationToken cancellationToken = default);
```

Endpoint:

```text
GET https://zonai.skland.com/web/v1/game/endfield/card/detail?roleId={roleId}&serverId={serverId}&userId={userId}
```

Response shape:

- The API returns the useful object under `data.detail`.
- `ReadDataAsync` currently deserializes `data`; either add a dedicated read helper for nested `detail`, or deserialize a wrapper model `SklandEndfieldCardData { Detail }` and return `Detail`.

Suggested wrapper:

```csharp
public sealed class SklandEndfieldCardData
{
    [JsonPropertyName("detail")]
    public SklandEndfieldCard? Detail { get; set; }
}
```

### Required Endfield Models

Use nullable/default-safe models because external schema is described as partially unverified by the upstream plugin.

Minimum model set for MVP:

- `SklandEndfieldCard`
  - `Base`
  - `Characters`
  - `Achieve`
  - `SpaceShip`
  - `Domain`
  - `Dungeon`
  - `BpSystem`
  - `DailyMission`
  - `WeeklyMission`
  - `Config`
  - `CurrentTs`
  - `QuickAccess`
- `SklandEndfieldPlayerBase`
  - `ServerName`, `RoleId`, `Name`, `CreateTime`, `SaveTime`, `LastLoginTime`, `Exp`, `Level`, `WorldLevel`, `AvatarUrl`, `MainMission`, `CharNum`, `WeaponNum`, `DocNum`
- `SklandEndfieldCharacter`
  - `CharData`, `Id`, `Level`, `UserSkills`, `BodyEquip`, `ArmEquip`, `FirstAccessory`, `SecondAccessory`, `TacticalItem`, `EvolvePhase`, `PotentialLevel`, `Weapon`, `Gender`, `OwnTs`
- Data submodels for character display: `CharData`, key/value pairs, skill, equipment, weapon, tactical item.
- Progression submodels for sections: `Dungeon`, `DailyMission`, `WeeklyMission`, `BpSystem`, `Domain`, `Settlement`, `SpaceShip`, `Room`, `Achieve`.

Add source-generation entries to `SklandJsonContext`:

- `SklandApiResponse<SklandEndfieldCardData>`
- Endfield request/response model types if needed by direct deserialization.

## Binding Selection

Add Endfield-specific selector in `SklandService`:

```text
PickEndfieldBinding(binding, gameBiz)
```

Rules:

1. Reject unsupported game biz except `endfield_cn` and `endfield_bilibili`.
2. Find `SklandBindingApp` where `AppCode == "endfield"`.
3. Prefer app `DefaultUid` if it matches a binding with non-empty `Uid`.
4. Otherwise choose the first non-deleted/non-empty binding. Current local `SklandBindingCharacter` lacks `isDelete` and `roles`, so extend it if needed.
5. Select role metadata:
   - Prefer `defaultRole` if upstream returns it.
   - Otherwise prefer first role with non-empty `roleId` and `serverId`.
6. Fail with a clear message if no Endfield binding/role exists.

Model extension needed for binding:

- Add `Roles: List<SklandBindingRole>` to `SklandBindingCharacter`.
- Add `DefaultRole` as `SklandBindingRole?` or `JsonElement?` depending actual schema stability.
- Add `IsDelete` if available.
- `SklandBindingRole`: `ServerId`, `RoleId`, `Nickname`, `Level`, `IsDefault`, `IsBanned`, `ServerType`, `ServerName`.

## Page Behavior

### Navigation / Feature Config

- Add `nameof(SklandPage)` to `endfield_cn` and `endfield_bilibili` configs.
- Keep `endfield_global` unchanged.
- Update contract tests that currently assert Endfield pages exclude Skland, narrowing expected pages by biz.

### Page Entry Guard

Update `IsSklandSupported`:

```text
arknights_cn, arknights_bilibili, endfield_cn, endfield_bilibili
```

### Login Flow

`CompleteLoginAsync(gameBiz, scanUrl, progress, ct)` branches after binding fetch:

- Arknights branch: existing flow unchanged.
- Endfield branch:
  1. Pick Endfield binding + role.
  2. Call `GetEndfieldCardAsync`.
  3. Map card detail to page result.

### Refresh Flow

Current refresh stores only Arknights result type. Replace with common page result or branch-specific stored current result:

- For Arknights: refresh player info + cards as today.
- For Endfield: refresh card detail using stored credential + selected Endfield binding/role/userId.

### Endfield Sections

Use existing section visual language, but change labels to Endfield concepts.

Recommended MVP layout:

1. Overview card
   - Name
   - Level / world level
   - Role ID redacted
   - Server name
   - Create time or last login/save time
2. Collection / account summary
   - Characters owned (`Base.CharNum` or `Characters.Count`)
   - Weapons (`Base.WeaponNum`)
   - Documents (`Base.DocNum`)
   - Achievements (`Achieve.Count`)
3. Realtime / progression
   - Stamina: `Dungeon.CurStamina / MaxStamina`; recovery based on `MaxTs` if parseable.
   - Daily: `DailyMission.DailyActivation / MaxDailyActivation`.
   - Weekly: `WeeklyMission.Score / Total`.
   - Protocol pass / battle pass: `BpSystem.CurLevel / MaxLevel`.
4. Base / world data
   - Domains and settlements from `Domain`.
   - Spaceship rooms count and characters assigned from `SpaceShip.Rooms`.
   - Main mission text from `Base.MainMission.Description`.
5. Character list
   - Rename heading to `我的协议者` or neutral `我的角色`.
   - Filters: all profession, all rarity, optional property/element, search.
   - Sorts: level/evolve, rarity, name.
   - Card fields: name, profession, property, rarity, level, evolve phase, potential, weapon name/refine/breakthrough, equipment summary.

Keep Arknights-specific labels (`我的干员`, `基建数据`, `理智`) only for Arknights mode; Endfield mode gets its own labels.

## Error Handling

- Empty scan / timeout behavior stays unchanged.
- Account without Endfield binding: show `森空岛账号未绑定终末地角色。` and restore login panel.
- Missing role metadata: show `终末地角色信息不完整，请在森空岛 App 中确认绑定后重试。`
- API non-zero/HTTP error: reuse existing `ReadDataAsync` behavior and show generic login/refresh failure; log details with redacted IDs.
- Do not silently fall back to Arknights binding or Global endpoints.

## Non-MVP Follow-up Design Notes

### Sign-in

Add after MVP if desired:

```text
POST https://zonai.skland.com/web/v1/game/endfield/attendance
Header sk-game-role: 3_{roleId}_{serverId}
```

Requires signed POST support in `SklandClient`; current helper only does signed GET.

### Gacha History

Starward already has Endfield gacha support in `ArknightsGachaClient` with CN/Bilibili provider verification. If Skland page later surfaces gacha summaries, reuse that existing client/credential flow instead of copying nonebot's role-token logic into Skland.

## Validation Strategy

- `dotnet build` for affected projects.
- `dotnet run --project src/Starward.ContractTests/Starward.ContractTests.csproj` or repository-equivalent contract test command.
- Add or update contract assertions:
  - Endfield CN/Bilibili include `SklandPage`.
  - Endfield Global does not include `SklandPage`.
  - Existing Arknights Skland support remains unchanged.
- Add model/client smoke tests if practical using mocked JSON:
  - Endfield nested `data.detail` deserializes.
  - Binding selector picks default role and rejects missing roles.

## Rollback Shape

A rollback should be localized to:

- Remove Endfield entries from `GameFeatureConfig`.
- Revert Endfield branch in `SklandService`/`SklandPage`.
- Keep added passive model types if harmless, or remove them with JsonContext entries.

No data migration is expected because MVP keeps credentials session-scoped.
