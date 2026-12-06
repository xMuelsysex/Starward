# Design: 鹰角游戏专用平台框架

## Status

Planning record created from grill session. This task is a follow-up under `05-20-arknights-hoyo-platform-differences` and should be implemented separately from the Arknights independent announcement window No-Go task.

## Architecture Goals

- Keep Hypergryph platform concerns separate from HoYoPlay.
- Centralize known game registration and capability truth source.
- Preserve current `arknights_cn` behavior while enabling future Arknights/Endfield/channel work to reuse the same registry.
- Avoid fake support: known game does not imply verified capability.
- Minimize first-stage migration risk by keeping `HypergryphGameId` as a compatibility adapter.
- Reuse or mirror existing HoYoPlay patterns where they are provider-neutral: `GameBiz` as persisted identity, short-lived display metadata cache, shared `GamePackage`/RPC task pipeline, execution-time metadata refetch, and capability gates before provider calls.

## Proposed Core Types

Location:

```text
src/Starward.Core/Hypergryph/
  HypergryphGameDescriptor.cs
  HypergryphGameCapability.cs
  HypergryphGameRegistry.cs
```

### HypergryphGameDescriptor

These descriptor and capability types are static in-code contracts, not JSON DTOs. Use `public sealed record` with `init` properties, keep them out of `HypergryphJsonContext`, and do not add a new DI service for them in stage 1.

```csharp
public sealed record HypergryphGameDescriptor
{
    public required GameBiz GameBiz { get; init; }

    public HypergryphLauncherIdentity? LauncherIdentity { get; init; }

    public HypergryphLocalGameIdentity? LocalIdentity { get; init; }

    public required HypergryphGameCapability Capability { get; init; }
}
```

Semantics:

- Descriptor exists: Starward recognizes this as a Hypergryph game/channel.
- Product family is represented by existing `GameBiz.Game`; do not add `GameKey` / `ProductKey` in stage 1.
- `LauncherIdentity` exists: Starward knows the verified launcher/API request identity.
- `LocalIdentity` exists: Starward knows verified local exe/config identity.
- Capability true: the related behavior is contract-proven and may be enabled.

### HypergryphLauncherIdentity

```csharp
public sealed record HypergryphLauncherIdentity
{
    public required string AppCode { get; init; }

    public required int Channel { get; init; }

    public required int SubChannel { get; init; }

    public string? LauncherAppCode { get; init; }

    public int LauncherSubChannel { get; init; }
}
```

### HypergryphLocalGameIdentity

```csharp
public sealed record HypergryphLocalGameIdentity
{
    public required string ExecutableName { get; init; }

    public string? DefaultInstallFolderName { get; init; }
}
```

### HypergryphGameCapability

```csharp
public sealed record HypergryphGameCapability
{
    public bool PackageMetadata { get; init; }

    public bool PackageInstall { get; init; }

    public bool LauncherFeed { get; init; }

    public bool Repair { get; init; }

    public bool Predownload { get; init; }

    public bool AnnouncementWindow { get; init; }

    public bool AnnouncementRedDot { get; init; }

    public bool Has(HypergryphGameCapabilityKind kind)
    {
        return kind switch
        {
            HypergryphGameCapabilityKind.PackageMetadata => PackageMetadata,
            HypergryphGameCapabilityKind.PackageInstall => PackageInstall,
            HypergryphGameCapabilityKind.LauncherFeed => LauncherFeed,
            HypergryphGameCapabilityKind.Repair => Repair,
            HypergryphGameCapabilityKind.Predownload => Predownload,
            HypergryphGameCapabilityKind.AnnouncementWindow => AnnouncementWindow,
            HypergryphGameCapabilityKind.AnnouncementRedDot => AnnouncementRedDot,
            _ => false,
        };
    }
}

public enum HypergryphGameCapabilityKind
{
    PackageMetadata,
    PackageInstall,
    LauncherFeed,
    Repair,
    Predownload,
    AnnouncementWindow,
    AnnouncementRedDot,
}
```

## HoYoPlay Patterns to Reuse or Learn

HoYoPlay currently separates identity into:

- `GameBiz`: Starward's persisted business identity, with product family available as `GameBiz.Game`.
- `GameId.Id`: HoYoPlay official game id used by `game_id` / `game_ids[]` request parameters.
- `LauncherId`: HoYoPlay launcher/API entry identity used by `launcher_id`.
- `GameConfig`: official local metadata such as `exe_file_name` and `installation_dir`; local version files still use Starward's existing `config.ini` convention.

Hypergryph stage 1 should mirror only the useful boundaries. Future design decisions should first check whether HoYoPlay/Starward already has a provider-neutral structure that fits; when it does, reuse or mirror that structure instead of asking for a new bespoke branch.

- Keep `GameBiz` as persisted Starward identity and use `GameBiz.Game` for product family instead of adding a new `GameKey`.
- Use `HypergryphLauncherIdentity` as the provider-specific equivalent of request identity, not as a HoYoPlay `LauncherId`.
- Use optional `HypergryphLocalGameIdentity` only where there is verified local evidence, because Hypergryph does not currently provide a HoYoPlay-style `GameConfig` contract; do not add a `ConfigFileName` field unless a future provider contract proves the file differs from Starward's existing `config.ini` convention.
- Keep `DefaultInstallFolderName` as recorded metadata only in stage 1. Existing install path generation still uses `Path.Combine(baseFolder, GameBiz)`; changing default install folder strategy is out of scope.
- Continue converting verified Hypergryph package metadata into existing `GamePackage` / RPC task models to reuse the install pipeline.
- When creating the temporary RPC `GameId` for Hypergryph packages, preserve current `arknights_cn -> "arknights"` compatibility, but ensure any future verified Hypergryph channel uses a task `GameId.Id` that does not collide with another install task; Starward `GameId.Equals` compares `Id` only.
- Copy HoYoPlayService's cache lesson: display metadata can be cached briefly, but install/update execution must fetch fresh official metadata.
- Copy HoYoPlay gate discipline: feature/UI/RPC paths must have capability checks before provider-specific calls.
- Do not copy HoYoPlay-specific notice/red-dot/repair/predownload semantics into Hypergryph without separate contracts.

## Registry

```csharp
public static class HypergryphGameRegistry
{
    public static HypergryphGameDescriptor? FromGameBiz(GameBiz gameBiz);

    public static bool IsKnown(GameBiz gameBiz);

    public static bool HasCapability(GameBiz gameBiz, HypergryphGameCapabilityKind capability);
}
```

`HasCapability(...)` returns effective capability, not just the raw bool from `HypergryphGameCapability`. For stage 1, all network/package/feed/repair/predownload/announcement capabilities require both the declared capability bool and a non-null `LauncherIdentity`. `PackageInstall` additionally requires `PackageMetadata` because install/update planning must fetch official package metadata before creating executable tasks.

Registry must be a static in-code contract. It should not read local JSON, remote config, user settings, or environment variables to decide capability.

Implementation should mirror existing Starward/HoYoPlay static mapping style (`GameId.FromGameBiz`, `LauncherId.FromGameBiz`, `GameFeatureConfig.FromGameBiz`): define static descriptor instances and return them from a `GameBiz` switch. Do not introduce a dictionary or public enumeration unless a real caller needs enumeration later.

### Initial Registry Entries

`arknights_cn`:

```csharp
new HypergryphGameDescriptor
{
    GameBiz = GameBiz.arknights_cn,
    LauncherIdentity = new()
    {
        AppCode = HypergryphClient.ArknightsAppCode,
        Channel = 1,
        SubChannel = 1,
        LauncherAppCode = HypergryphClient.HypergryphLauncherAppCode,
        LauncherSubChannel = 1,
    },
    LocalIdentity = new()
    {
        ExecutableName = "Arknights.exe",
        DefaultInstallFolderName = GameBiz.arknights_cn,
    },
    Capability = new()
    {
        PackageMetadata = true,
        PackageInstall = true,
        LauncherFeed = true,
    },
}
```

Other known Hypergryph game biz values:

```text
arknights_global
arknights_bilibili
endfield_cn
endfield_global
endfield_bilibili
```

They should be registered as known with no launcher/local identity and all capabilities false.

Each known game should have its own static descriptor instance, including unverified games. Unknown `GameBiz` values return `null` from `FromGameBiz(...)`; do not synthesize disabled descriptors for unknown values.

## Compatibility Strategy

### Keep HypergryphGameId Temporarily

`HypergryphGameId` remains the execution-path type for current clients and RPC code. Do not mark it or its capability adapter properties `[Obsolete]` in stage 1; it is still an active compatibility adapter.

It should become an adapter over `HypergryphGameRegistry`:

```csharp
public static HypergryphGameId? FromGameBiz(GameBiz gameBiz)
{
    HypergryphGameDescriptor? descriptor = HypergryphGameRegistry.FromGameBiz(gameBiz);
    HypergryphLauncherIdentity? identity = descriptor?.LauncherIdentity;
    if (descriptor is null || identity is null)
    {
        return null;
    }

    return new HypergryphGameId
    {
        GameBiz = descriptor.GameBiz,
        AppCode = identity.AppCode,
        Channel = identity.Channel,
        SubChannel = identity.SubChannel,
        LauncherAppCode = identity.LauncherAppCode,
        LauncherSubChannel = identity.LauncherSubChannel,
    };
}
```

Capability adapter properties:

```csharp
public bool HasVerifiedPackageContract
    => HypergryphGameRegistry.HasCapability(GameBiz, HypergryphGameCapabilityKind.PackageInstall);

public bool HasVerifiedPackageViewContract
    => HypergryphGameRegistry.HasCapability(GameBiz, HypergryphGameCapabilityKind.PackageMetadata);

public bool HasVerifiedRepairContract
    => HypergryphGameRegistry.HasCapability(GameBiz, HypergryphGameCapabilityKind.Repair);

public bool HasVerifiedPredownloadContract
    => HypergryphGameRegistry.HasCapability(GameBiz, HypergryphGameCapabilityKind.Predownload);
```

### Gating Migration

Update first-stage gates:

| Current area | New source |
| --- | --- |
| `HypergryphGameId.IsKnownGameBiz` | `HypergryphGameRegistry.IsKnown` |
| `GameLauncherService.IsHypergryphGame` | `HypergryphGameRegistry.IsKnown` |
| `HypergryphClient.GetLatestGameAsync` metadata guard | `PackageMetadata` |
| `CanCheckGamePackage` | `PackageMetadata` |
| `CanInstallGamePackage` | `PackageInstall` |
| `CanRepairGame` | `Repair` |
| `CanPreDownloadGame` | `Predownload` |
| `GetGameExeName` Hypergryph branch | `LocalIdentity.ExecutableName` |
| `HypergryphLauncherContentService` support check | `LauncherFeed` |

Execution path signatures may remain unchanged in this phase:

- `HypergryphClient.GetLatestGameAsync(HypergryphGameId, ...)`
- `HypergryphClient.GetLauncherContentAsync(HypergryphGameId, ...)`
- RPC package preparation using `HypergryphGameId.FromGameBiz(...)`

## Boundaries

- Do not alter `GameId.FromGameBiz(...)` or `LauncherId.FromGameBiz(...)` to return non-null for Hypergryph games.
- Do not enable `GameFeatureConfig.InGameNoticesWindow` for Arknights/Hypergryph games.
- Do not turn No-Go research into false capability.
- Do not move HoYoPlay games into this registry.
- Do not add user-editable capability switches.
- Do not let this registry replace `GameFeatureConfig` page/navigation decisions.
- Do not make `GameBiz.IsKnown()` depend on this registry.
- Do not add Hypergryph package metadata caching in stage 1; keep execution metadata refetching as the safety boundary.

## Validation Strategy

- Capability assertions:
  - `arknights_cn`: package metadata/install/feed true; repair/predownload/announcement false.
  - all other Hypergryph game biz values: known true but all capabilities false.
- Identity assertions:
  - `HypergryphGameId.FromGameBiz(arknights_cn)` returns equivalent current values.
  - `HypergryphGameId.FromGameBiz(endfield_cn)` returns null until identity is verified.
- Regression checks:
  - `GameId.FromGameBiz(arknights_cn)` remains null.
  - `LauncherId.FromGameBiz(arknights_cn)` remains null.
  - existing HoYoPlay games unchanged.
  - `arknights_cn` feed/package behavior unchanged.
