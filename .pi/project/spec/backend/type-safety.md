# Backend Type Safety Guidelines

> Starward backend type safety means C#/.NET nullability, explicit service contracts, Dapper models, and source-generator-aware code. It is not TypeScript or schema-library guidance.

## Game Identity and HoYoPlay Boundaries

### 1. Scope / Trigger
- Trigger: backend/core code maps `GameBiz` into HoYoPlay identifiers, launcher IDs, install paths, or feature metadata.
- `GameBiz.IsKnown()` means Starward recognizes the business identity; it does not imply HoYoPlay support.

### 2. Signatures
```csharp
public static GameId? GameId.FromGameBiz(GameBiz gameBiz);
public static string? LauncherId.FromGameBiz(GameBiz biz);
public bool GameBiz.IsKnown();
```

### 3. Contracts
- `GameId.FromGameBiz(...)` returns a non-null value only for HoYoPlay-backed games.
- `LauncherId.FromGameBiz(...)` must not infer non-HoYoPlay games from suffixes such as `_cn` or `_global`.
- Supported non-HoYoPlay games may be known `GameBiz` values while both HoYoPlay `GameId` and `LauncherId` are `null`.

### 4. Validation & Error Matrix
| Condition | Behavior |
| --- | --- |
| HoYoPlay-backed `GameBiz` | Return existing `GameId` / launcher ID mapping |
| Known non-HoYoPlay `GameBiz` | Return `null` for HoYoPlay IDs; keep `IsKnown()` true |
| Unknown `GameBiz` | Return `null` and keep unsupported/default behavior |
| Caller needs HoYoPlay metadata | Require non-null `GameId` before service call |

### 5. Good/Base/Bad Cases
- Good: `arknights_cn` is known but `GameId.FromGameBiz(arknights_cn)` and `LauncherId.FromGameBiz(arknights_cn)` return `null`.
- Base: existing HoYoverse values keep their persisted strings and mappings.
- Bad: `value.EndsWith("_cn") => ChinaOfficial` catching a known non-HoYoPlay game.

### 6. Tests Required
- Assert all existing HoYoverse `GameBiz` values map to the same `GameId` and launcher IDs as before.
- Assert known non-HoYoPlay `GameBiz` values return `null` for HoYoPlay IDs.
- Assert callers skip HoYoPlay metadata paths when `GameId` is `null`.

### 7. Wrong vs Correct
#### Wrong
```csharp
string value when value.EndsWith("_cn") => LauncherId.ChinaOfficial,
```

#### Correct
```csharp
GameBiz.arknights_cn => null,
string value when value.EndsWith("_cn") => LauncherId.ChinaOfficial,
```

## RPC Package Task Identity

### 1. Scope / Trigger
- Trigger: code creates or accepts `GameInstallRequest`, `GameInstallContextDTO`, `GameInstallContext`, or `UninstallGameRequest` for install, update, repair, predownload, uninstall, or package planning.
- Trigger: code maps the separate RPC `game_biz` and `game_id` fields back into a `GameId`.

### 2. Signatures
```csharp
public partial class GameInstallRequest
{
    public string GameBiz { get; set; }
    public string GameId { get; set; }
    public GameId GetGameId();
}

public partial class UninstallGameRequest
{
    public string GameBiz { get; set; }
    public string GameId { get; set; }
    public string InstallPath { get; set; }
}

public Task GamePackageService.PrepareGamePackageAsync(GameInstallContext context, CancellationToken cancellationToken = default);
public Task GameUninstallService.UninstallGameAsync(UninstallGameRequest request, CancellationToken cancellationToken = default);
public bool GameInstallService.TryGetTask(GameId gameId, out GameInstallContext? context);
public GameInstallContextDTO GameInstallService.PauseTask(GameInstallRequest request);
public GameInstallContextDTO GameInstallService.StopTask(GameInstallRequest request);
```

### 3. Contracts
- RPC package execution must treat `game_biz` as the provider identity and `game_id` as the provider-specific canonical package id for that same `GameBiz`.
- The RPC sidecar must validate the pair before any HoYoPlay/Hypergryph HTTP request, task-file planning, directory creation/deletion, audio-language write, config write, download, extraction, or cleanup.
- The main app must also validate `GameInstallContextDTO` task identities received from RPC sync/progress streams before adding or updating local task state.
- For HoYoPlay games, the accepted pair is exactly `GameId.FromGameBiz(gameBiz)`.
- For Hypergryph games with verified package identity, the accepted pair is exactly `HypergryphGamePackageConverter.CreateGameId(HypergryphGameId.FromGameBiz(gameBiz))`.
- Known Hypergryph games without a verified package identity remain unsupported even if the RPC caller supplies a plausible `game_id`.
- Unknown or suffix-only values such as `unknown_cn` and `unknown_global` must stay unsupported; do not infer a launcher/provider from the suffix.
- Install task dictionaries must not trust `GameId.Equals(...)` or `GetHashCode()` for package-bound identity checks, because `GameId` equality is id-only for legacy HoYoPlay use. Validate `GameBiz/GameId`, convert to the canonical package task identity, and use that canonical key for `_tasks.TryGetValue(...)`, `_tasks.TryRemove(...)`, pause, stop, continue, and uninstall task-cancellation lookups.
- Package task operation must be validated at the app boundary as well as the RPC boundary. Forged RPC DTOs or local `GameId` overload calls for unsupported Hypergryph `Repair`, `Predownload`, or `Uninstall` must be rejected before app local `_tasks` insertion/update, hardlink lookup, or RPC request creation.

### 4. Validation & Error Matrix
| Condition | Behavior |
| --- | --- |
| HoYoPlay `GameBiz` with canonical HoYoPlay `GameId.Id` | Allow existing HoYoPlay package planning |
| HoYoPlay `GameBiz` with forged or Hypergryph `GameId.Id` | Reject before HoYoPlay HTTP |
| Hypergryph `GameBiz` with canonical Hypergryph task id | Continue to Hypergryph capability and metadata gates |
| Hypergryph `GameBiz` with forged HoYoPlay `GameId.Id` | Reject before Hypergryph HTTP |
| Known Hypergryph `GameBiz` without launcher identity | Reject as unsupported before directory creation |
| Unknown `GameBiz` with `_cn`, `_global`, or `_bilibili` suffix | Reject as unsupported before provider HTTP and before directory creation |
| Pause/stop request with canonical `game_id` but forged `game_biz` | Reject before active task lookup/removal/cancel |
| Uninstall request with forged or unknown identity | Reject before deleting the install directory |
| Uninstall request matching another active task by `GameId.Id` only | Reject before canceling the active task |
| RPC sync/progress DTO with forged or unknown identity | Skip or mark the local update invalid before it enters normal task state |
| RPC sync/progress DTO with canonical identity but unsupported operation | Skip or mark the local update invalid before it enters normal task state |

### 5. Good/Base/Bad Cases
- Good: `arknights_cn` install uses the Hypergryph canonical task id generated from its verified launcher identity, then refetches official metadata before planning files.
- Good: `arknights_global` install request is rejected before an install directory is created, even if the caller sends `game_id=arknights`.
- Good: a forged pause request `{ game_biz = "hk4e_cn", game_id = "arknights" }` does not pause the real `arknights_cn` task even though legacy `GameId.Equals(...)` compares only `Id`.
- Good: forged uninstall requests leave the install directory and files untouched.
- Good: forged progress DTOs from the RPC sidecar are logged and ignored instead of creating a local resumable task.
- Base: existing HoYoPlay requests from the main app continue to send the canonical `GameId.FromGameBiz(...)` pair.
- Bad: raw RPC request `{ game_biz = "hk4e_cn", game_id = "arknights" }` reaches HoYoPlay `GetGameConfigAsync`.
- Bad: `PauseTask`, `StopTask`, or uninstall controller looks up `_tasks` with `request.GetGameId()` before validating and canonicalizing the identity.
- Bad: raw RPC request `{ game_biz = "unknown_cn", game_id = "unknown_cn" }` reaches HoYoPlay by suffix inference.

### 6. Tests Required
- Assert `GamePackageService.PrepareGamePackageAsync(...)` rejects forged HoYoPlay and Hypergryph `GameBiz`/`GameId` pairs before HTTP.
- Assert `GameInstallService.PrepareGameInstallTaskAsync(...)` rejects forged or unknown pairs before creating the install directory.
- Assert `GameInstallService.PauseTask(...)` and `StopTask(...)` reject forged same-id/different-`GameBiz` pairs before active task lookup/removal/cancel.
- Assert `GameUninstallService.UninstallGameAsync(...)` rejects forged or unknown pairs before deleting the install directory.
- Assert the RPC uninstall controller validates request identity before `TryGetTask(...)` or active task cancellation.
- Assert app-side task sync/progress handling rejects forged or unknown DTO identities before local task insertion/update.
- Assert app-side task sync/progress handling rejects unsupported operations before local task insertion/update.
- Assert app-side `GameId` start/uninstall overloads validate identity and capability before hardlink lookup or RPC request creation.
- Assert normal unsupported Hypergryph capability failures still happen before task-file creation and directory creation.

### 7. Wrong vs Correct
#### Wrong
```csharp
var gameId = new GameId { GameBiz = request.GameBiz, Id = request.GameId };
await packageService.PrepareGamePackageAsync(context);
```

#### Correct
```csharp
GameId expected = GameId.FromGameBiz(gameBiz) ?? CreateVerifiedProviderTaskId(gameBiz);
if (request.GameId != expected.Id)
{
    throw new InvalidOperationException("Package task identity mismatch.");
}
```

#### Wrong
```csharp
if (_tasks.TryGetValue(request.GetGameId(), out GameInstallContext? task))
{
    task.Cancel(GameInstallState.Paused);
}
```

#### Correct
```csharp
GameId canonicalGameId = GameInstallIdentityValidator.GetCanonicalPackageTaskIdentity(request.GetGameId());
if (_tasks.TryGetValue(canonicalGameId, out GameInstallContext? task))
{
    task.Cancel(GameInstallState.Paused);
}
```

## Launcher Capability Gating for Non-HoYoPlay Games

### 1. Scope / Trigger
- Trigger: launcher services or UI add support for a known game whose install/update metadata is not provided by HoYoPlay.
- Capability checks are required before code calls HoYoPlay package, branch, repair, install, update, or predownload services.

### 2. Signatures
```csharp
public static bool GameLauncherService.IsHoYoPlayGame(GameBiz gameBiz);
public static bool GameLauncherService.IsHypergryphGame(GameBiz gameBiz);
public static bool GameLauncherService.CanCheckGamePackage(GameBiz gameBiz);
public static bool GameLauncherService.CanInstallGamePackage(GameBiz gameBiz);
public static bool GameLauncherService.CanRepairGame(GameBiz gameBiz);
public static bool GameLauncherService.CanPreDownloadGame(GameBiz gameBiz);
public static bool GameLauncherService.CanDirectLaunchGame(GameBiz gameBiz);
public static string? GameLauncherService.GetGameExeName(GameBiz gameBiz);
public Task<Process?> GameLauncherService.StartGameAsync(GameBiz gameBiz);

public static HypergryphGameDescriptor? HypergryphGameRegistry.FromGameBiz(GameBiz gameBiz);
public static bool HypergryphGameRegistry.IsKnown(GameBiz gameBiz);
public static bool HypergryphGameRegistry.HasCapability(GameBiz gameBiz, HypergryphGameCapabilityKind capability);
```

### 3. Contracts
- `IsHoYoPlayGame(...)` is the gate for HoYoPlay-only metadata operations.
- `IsHypergryphGame(...)` must use `HypergryphGameRegistry.IsKnown(...)`, not HoYoPlay ids or suffix inference.
- `CanCheckGamePackage`, `CanInstallGamePackage`, `CanRepairGame`, and `CanPreDownloadGame` must return `false` for known non-HoYoPlay games until that provider's registry/capability contract verifies the exact operation.
- For Hypergryph games, `HypergryphGameRegistry.HasCapability(...)` is the effective capability source for launcher/package gates; raw descriptor booleans are not enough when a capability requires provider identity and that identity is absent.
- Provider-bound capabilities such as package metadata/install, launcher feed, repair, predownload, and announcement red-dot require verified provider identity. Public Web-only capabilities such as the current Arknights announcement window may be gated by a separately verified URL/privacy contract instead.
- `GetGameExeName(GameBiz)` may return a non-HoYoPlay executable name only from verified local identity such as `HypergryphGameDescriptor.LocalIdentity.ExecutableName`; do not infer by product family or suffix.
- `CanDirectLaunchGame(...)` may be `true` for a non-HoYoPlay game only when either a user-configured executable path exists or a verified `HypergryphGameDescriptor.LocalIdentity.ExecutableName` exists in the user-located install folder.
- `StartGameAsync(GameBiz)` must not infer or hard-code an unverified game executable name. Verified local executable identity may be used only for local launch/process tracking and must not imply package/feed/account capability.
- A user-configured custom launch executable is a launch target, not verified game identity. `GetGameProcessAsync(GameBiz)`, playtime logging, running-game state, and screenshot capture must not use that helper executable name when `GetGameExeName(GameBiz)` is null.

### 4. Validation & Error Matrix
| Condition | Behavior |
| --- | --- |
| HoYoPlay game | Existing install/update/repair/predownload behavior remains available |
| Known non-HoYoPlay game with no custom executable and no verified local exe in the located install folder | Preserve manual path setting; show unsupported/fallback state for unsupported launch/update-like actions |
| Known non-HoYoPlay game with custom executable | Launch only that user-configured executable and optional start arguments |
| Known Hypergryph game with verified local exe and user-located install path | Allow direct local launch/process tracking; keep package/feed/account capabilities gated separately |
| Known Hypergryph game with verified package capability | Use Hypergryph package/feed path; do not map it to HoYoPlay `GameId` or `LauncherId` |
| Missing verified package/update contract | Do not call HoYoPlay package, branch, repair, update, predownload, or install services |

### 5. Good/Base/Bad Cases
- Good: `arknights_cn` package metadata/install and launcher feed are enabled by `HypergryphGameRegistry` while HoYoPlay `GameId`/`LauncherId` stay `null`.
- Good: `endfield_cn` can use its verified Hypergryph package metadata/install capability and `Endfield.exe` executable identity, while repair/predownload/feed/account stay disabled.
- Good: `endfield_global` can be known, use verified local-only `Endfield.exe` identity after a user locates an install folder, and still keep package/repair/predownload/feed/account disabled.
- Good: unverified Hypergryph values such as `endfield_bilibili` can be known but keep package/repair/predownload/feed disabled and do not guess an exe name.
- Base: Genshin/Star Rail/BH3/ZZZ still use `GameId` and existing HoYoPlay services.
- Bad: adding `GetGameExeName(GameBiz.endfield_bilibili) => "Endfield.exe"` without verified Bilibili Endfield PC install evidence.

### 6. Tests Required
- Assert unsupported non-HoYoPlay launcher state does not call `GetLatestGameVersionAsync`, `StartUpdateAsync`, `StartRepairAsync`, `StartPredownloadAsync`, or package metadata APIs.
- Assert verified Hypergryph package/feed paths go through `HypergryphGameRegistry.HasCapability(...)` before provider calls.
- Assert manual path persistence uses `GameBiz` APIs and survives without `GameId`.
- Assert custom executable launch uses the persisted executable path and does not infer an executable name.
- Assert verified local-exe launch requires both a persisted install folder and an existing executable file under that folder.
- Assert existing HoYoPlay game launch/update decisions are unchanged.

### 7. Wrong vs Correct
#### Wrong
```csharp
var latest = await _gameLauncherService.GetLatestGameVersionAsync(CurrentGameId);
```

#### Correct
```csharp
if (GameLauncherService.CanCheckGamePackage(CurrentGameBiz))
{
    var latest = await _gameLauncherService.GetLatestGameVersionAsync(CurrentGameId);
}
```


## Playtime Worker Identity for GameBiz-Only Games

### 1. Scope / Trigger
- Trigger: code starts or handles the `playtime --biz <gameBiz> --pid <pid>` command, URL-protocol playtime recording, custom-launch tracking, or running-game registration for a non-HoYoPlay `GameBiz`.
- The worker entry is a separate process boundary. It must defend itself even when the normal caller already validated the PID.

### 2. Signatures
```csharp
public Task PlayTimeService.LogPlayTimeAsync(GameBiz biz, int pid);
public void PlayTimeService.StartProcessToLog(GameBiz gameBiz, int pid);
public Task<Process?> PlayTimeService.StartProcessToLogAsync(GameBiz gameBiz);
public static string? GameLauncherService.GetGameExeName(GameBiz gameBiz);
```

Command shape:

```text
Starward.exe playtime --biz <gameBiz> --pid <pid>
```

### 3. Contracts
- `LogPlayTimeAsync(GameBiz, pid)` must load the target process and verify identity before writing any `PlayTimeItem`.
- HoYoPlay-backed games may keep their existing `GameId` / HoYoPlay config identity path.
- GameBiz-only non-HoYoPlay games must compare `Process.ProcessName` against `GameLauncherService.GetGameExeName(gameBiz)` without the `.exe` suffix.
- If `GetGameExeName(gameBiz)` is null, the worker must return without logging; this means the selected game has no verified local executable identity.
- A user-configured custom launch executable, third-party tool, script, launcher, or helper process is not a verified game process and must not be used by `LogPlayTimeAsync`, `StartProcessToLog`, running-game state, or screenshot capture.
- URL-protocol and command-line playtime entry points may pass only `GameBiz` and `pid`; they must not derive identity from protocol-supplied executable paths or custom launch paths.

### 4. Validation & Error Matrix
| Condition | Behavior |
| --- | --- |
| HoYoPlay-backed `GameBiz` | Preserve existing HoYoPlay playtime behavior |
| Known Hypergryph `GameBiz` with verified local executable and matching process name | Start logging playtime for that process |
| Known Hypergryph `GameBiz` with no verified local executable | Do not log playtime for the PID |
| PID belongs to a custom-launch helper or script | Do not log playtime for the PID |
| PID belongs to the expected process name but another worker already records it | Do not start a duplicate worker |
| PID no longer exists | Log the controlled error path already used by playtime handling |

### 5. Good/Base/Bad Cases
- Good: `endfield_global` can log `Endfield.exe` after the user launches a located install folder, because its local executable identity is verified.
- Good: `arknights_global` with only a custom helper path can launch the helper, but the playtime worker returns without treating that helper as the game process.
- Base: HoYoPlay games continue to resolve missing executable names from HoYoPlay config.
- Bad: `LogPlayTimeAsync(GameBiz.arknights_global, helperPid)` writes `Start` / `Play` records for `SomeLauncher.exe`.
- Bad: URL protocol code uses `install_path`, a custom launch executable path, or `Path.GetFileNameWithoutExtension(...)` as the GameBiz-only playtime identity.

### 6. Tests Required
- Assert `LogPlayTimeAsync(GameBiz, pid)` verifies process identity before `LogStartState(...)`.
- Assert GameBiz-only playtime identity comes from `GameLauncherService.GetGameExeName(gameBiz)`.
- Assert `LogPlayTimeAsync`, `StartProcessToLog(GameBiz, pid)`, and URL-protocol playtime paths do not use `GetThirdPartyToolPath`, `GetEnableCustomLaunch`, or a protocol/custom-launch path as process identity.
- Assert `GameLauncherService.GetGameProcessAsync(GameBiz)`, running-game registration, and screenshot folder resolution use verified executable identity or `GameBiz` fallback, not custom launch helpers.

### 7. Wrong vs Correct
#### Wrong
```csharp
// Wrong: protocol/helper PID can be any process.
await playtime.LogPlayTimeAsync(biz, pid);
```

#### Correct
```csharp
var process = Process.GetProcessById(pid);
string? exeName = GameLauncherService.GetGameExeName(biz);
if (exeName is null || process.ProcessName != exeName.Replace(".exe", ""))
{
    return;
}
await LogVerifiedProcessAsync(biz, process);
```


## C# Nullability

- Respect nullable annotations on models, services, and API contracts.
- Use local null checks when data can genuinely be absent.
- Preserve established null-suppression patterns where lifecycle or DI guarantees assignment.
- Do not add blanket rules that ban all `!`; Starward uses intentional suppression in controlled places.

Common accepted patterns include:

- `AppConfig.GetService<T>()!` after service provider construction.
- `AppConfig.GetLogger<T>()!` for registered loggers.
- XAML/MVVM lifecycle fields initialized by generated or framework code.

## Service Contracts

- Prefer named request/response/model types already used by the feature.
- Keep return values explicit: nullable return, default return, thrown exception, and logged fallback should each mean different things.
- Follow nearby service conventions before introducing a new result wrapper.
- Do not model C# service contracts after JavaScript discriminated unions unless the project already has an equivalent type.

## Database Model Safety

- Keep SQL column names, Dapper model properties, and migration statements aligned.
- Use `DatabaseService.CreateConnection()` for app database access.
- Verify nullable database columns map to nullable C# properties.
- Avoid changing persisted type meaning without reviewing all reads, writes, and migrations.

## External Data Boundaries

At external boundaries such as APIs, files, registry values, process input, or RPC:

- Validate required fields before use.
- Normalize values once at the boundary where possible.
- Log unexpected invalid data when it helps diagnosis.
- Preserve intentional fallback/default behavior for compatibility paths.

## Source Generators and Partial Types

Starward uses source-generated code in MVVM and related patterns.

- Check generated member conventions before renaming source fields.
- Keep partial classes and attributes consistent with nearby code.
- Do not assume a property is unused just because it is referenced only by XAML or generated code.

## Quick Reference

| Concern | Guidance |
| --- | --- |
| Nullability | Check when uncertain; preserve controlled suppressions |
| Validation | C# guards and boundary normalization |
| Persistence | Dapper models match SQLite schema |
| Service types | Named C# models/contracts |
| Generated code | Respect CommunityToolkit.Mvvm and partial patterns |

## Real Reference Files

- `src/Starward/AppConfig.ServiceProvider.cs`
- `src/Starward/Features/Database/DatabaseService.cs`
- `src/Starward/Frameworks/PageBase.cs`
