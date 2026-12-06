# Frontend Type Safety

> Starward frontend type safety is C# nullability plus WinUI/XAML lifecycle realities, not TypeScript/Zod validation.

## C# and XAML Reality

WinUI code often has fields and properties initialized by XAML, by generated code, or during page/window lifecycle. This means strict constructor-only initialization is not always practical.

The repository already relaxes some diagnostics in `.editorconfig` for this reality, including source-generator and nullability-related cases.

## MVVM Source Generators

CommunityToolkit.Mvvm source generators are used in the UI layer:

- `[INotifyPropertyChanged]`
- `[ObservableProperty]`
- `[RelayCommand]`

Generated members may not be visible in the source file. Do not duplicate generated properties or commands manually just to satisfy local readability.

## Nullability and `!`

Do not blanket-ban null-forgiving operators in Starward UI code.

Accepted cases include:

- XAML-initialized members where the generated `InitializeComponent()` path guarantees runtime initialization;
- `AppConfig.GetService<T>()!` and `AppConfig.GetLogger<T>()!` service locator helpers;
- unload/cleanup patterns that set fields to `null!` when the object is no longer meant to be used.

Use explicit nullable types and checks when a value can genuinely be absent during normal operation.

## Nullable GameId Bindings for Known Non-HoYoPlay Games

### 1. Scope / Trigger
- Trigger: XAML pages or reusable controls bind to `CurrentGameId` while the selected `GameBiz` may not have HoYoPlay metadata.
- This is a cross-layer UI contract: `GameBiz` drives selection and feature gating; `GameId?` is only for HoYoPlay-specific controls.

### 2. Signatures
```csharp
public GameBiz CurrentGameBiz { get; }
public GameId? CurrentGameId { get; }
public GameId? CurrentGameId { get; set; } // reusable controls that can be hidden for non-HoYoPlay games
```

### 3. Contracts
- Controls that call HoYoPlay services must accept `GameId?` or be hidden before they load when `CurrentGameId` is `null`.
- Pages that support non-HoYoPlay games must pass `CurrentGameBiz` into dialogs/services that can operate without HoYoPlay metadata.
- Shell-level visual controls that can render for non-HoYoPlay games must bind `CurrentGameBiz` in addition to `CurrentGameId?`, then use local `GameBiz` fallback assets when `CurrentGameId` is `null`.
- `x:Bind CurrentGameId` alone is not a safety guarantee; the receiving control must either handle `null` or be conditionally hidden/unloaded.

### 4. Validation & Error Matrix
| Condition | Behavior |
| --- | --- |
| `CurrentGameId` is non-null | HoYoPlay-backed controls may initialize normally |
| `CurrentGameId` is null and control is HoYoPlay-only | Hide or return before service calls |
| `CurrentGameId` is null but `CurrentGameBiz` is known | Keep page usable for supported non-HoYoPlay operations |
| `CurrentGameId` is null and shell visuals need game-specific assets | Resolve icon/background by `CurrentGameBiz.Game`, not by HoYoPlay `GameInfo` |
| Dialog needs install path/custom executable | Use `GameBiz` persistence APIs, not `GameId` APIs |

### 5. Good/Base/Bad Cases
- Good: `GameBannerAndPost`, auth-login, cloud-game, and daily-note controls guard `CurrentGameId is null` before HoYoPlay calls.
- Base: existing HoYoPlay pages keep non-null `GameId` behavior.
- Bad: `await _hoYoPlayService.GetGameContentAsync(CurrentGameId);` inside a control that can load for a known non-HoYoPlay game.

### 6. Tests Required
- Assert navigating to a known non-HoYoPlay launcher page does not crash XAML binding initialization.
- Assert HoYoPlay-only controls are hidden or no-op when `GameId` is absent.
- Assert app-shell backgrounds and selector icons use local fallback assets for known non-HoYoPlay games.
- Assert settings dialogs can still edit install path and custom executable by `GameBiz`.

### 7. Wrong vs Correct
#### Wrong
```csharp
await new GameLauncherSettingDialog { CurrentGameId = CurrentGameId }.ShowAsync();
```

#### Correct
```csharp
await new GameLauncherSettingDialog
{
    CurrentGameBiz = CurrentGameBiz,
    CurrentGameId = CurrentGameId,
}.ShowAsync();
```

## GameBiz-Only Selector Display Models

### 1. Scope / Trigger
- Trigger: selector or game-switching UI displays a known game whose metadata does not come from HoYoPlay `GameInfo`.

### 2. Signatures
```csharp
public sealed class GameBizIcon
{
    public GameBiz GameBiz { get; set; }
    public GameId? GameId { get; set; }
}

public sealed class GameBizDisplay
{
    public GameBiz GameBiz { get; set; }
    public GameInfo? GameInfo { get; set; }
    public string ThumbnailUrl { get; }
    public string LogoUrl { get; }
    public string IconUrl { get; }
    public string GameName { get; }
}

private static bool TryGetCustomLaunchPath(GameBiz gameBiz, out string? customLaunchPath);
```

### 3. Contracts
- `GameBiz` is the durable selector identity and is required for every selector entry.
- `GameId?` and `GameInfo?` are HoYoPlay metadata bridges and may be `null` for known non-HoYoPlay games.
- XAML data templates must bind through safe display properties instead of directly dereferencing `GameInfo.Display.*`.
- Placeholder images may be used only as non-authoritative image sources when no verified artwork exists; the selector card must still render a visible text fallback from `GameName`.
- Known non-HoYoPlay entries should use verified bundled artwork before generic placeholders when static official/public artwork has been checked into `Assets/Image`.
- Current bundled Hypergryph selector fallbacks are `icon_arknights.jpg` / `thumbnail_arknights.jpg` and `icon_endfield.jpg` / `thumbnail_endfield.jpg`.
- Known Hypergryph entries do not have HoYo/HYP/Hoyolab/Bilibili server icon artwork. Use `HypergryphGameRegistry.IsKnown(...)` to switch those server indicators to stable text badges (`CN`, `GL`, `B`) wherever `GameBizIcon` is rendered.
- For custom-launch-only Hypergryph entries, an enabled custom executable path may count as local selector/installed-list UX evidence. It must not be treated as a package-install contract, guessed install folder, registry discovery source, screenshot folder identity, or playtime process identity.
- Selector availability is explicit: `arknights_global` and `endfield_global` remain known compatibility identities, while `AllGameBizs`, `IsSelectableGameBiz`, language-family defaults, and `HypergryphAutoSearchCandidates` exclude them. `arknights_bilibili` remains selectable.

### 4. Validation & Error Matrix
| Condition | Behavior |
| --- | --- |
| HoYoPlay `GameInfo` exists | Use remote thumbnail, logo, icon, and localized display name |
| Known non-HoYoPlay `GameBiz` has no `GameInfo` and has verified bundled artwork | Use the bundled icon/thumbnail and keep the text fallback visible where the template expects it |
| Known non-HoYoPlay `GameBiz` has no `GameInfo` and no verified bundled artwork | Display fallback name visibly and use placeholder images only as non-authoritative sources without throwing |
| Known Hypergryph `GameBiz` is rendered in selector, pinned-icon list, or launcher settings dialog | Hide generic server image semantics and show the text badge for the selected server |
| Selectable custom-launch-only Hypergryph entry has `EnableCustomLaunch=true` and a valid custom executable path | Auto-search may select the `GameBiz`, and the installed-list UX may show the executable path with no directory-size contribution |
| Compatibility-only `arknights_global` or `endfield_global` has persisted configuration | Keep the identity known for existing state, but do not surface it in selector families, pinned choices, or auto-search |
| Custom-launch executable exists but package metadata/install is unverified | Keep install/update/repair/predownload/package-view disabled and do not infer a game process name from the custom executable |
| User selects a GameBiz-only entry | Persist and emit `GameBiz` with `GameId` set to `null` |
| HoYoPlay selector entry | Preserve existing `GameId` emission and pinned behavior |

### 5. Good/Base/Bad Cases
- Good: Arknights selector display stores `GameBiz.arknights_cn`, exposes `GameId = null`, binds `ThumbnailUrl` / `LogoUrl` / `IconUrl`, and overlays `GameName` when image metadata is missing.
- Good: Endfield selector display stores the selected `endfield_*` `GameBiz`, exposes `GameId = null`, and uses `icon_endfield.jpg` / `thumbnail_endfield.jpg` as static bundled fallbacks without enabling package/feed/account capabilities.
- Good: Hypergryph server variants render `CN`, `GL`, or `B` text badges consistently in the selector header, server list, pinned game icons, and launcher settings dialog.
- Good: `arknights_bilibili` with a user-enabled custom executable can appear in auto-search/pinned UX while its capability registry remains authoritative.
- Good: `arknights_global` remains recognized by `GameBiz.IsKnown()` for persisted compatibility state while selector and auto-search paths omit it.
- Base: HoYoPlay entries still hydrate from `GameInfo.Display.*` through the display model.
- Bad: `Source="{x:Bind GameInfo.Display.Icon.Url}"` in a template that can receive a GameBiz-only display item.
- Bad: using `GetGameExeName`, HoYoPlay registry keys, or a custom-launch helper executable to infer that an unverified Hypergryph game has package install, screenshot, or playtime process identity support.

### 6. Tests Required
- Assert Arknights appears in the selector when `GameBiz.arknights_cn` is known.
- Assert Endfield appears with bundled icon/thumbnail fallbacks when the selected `GameBiz` has no HoYoPlay `GameInfo`.
- Assert Hypergryph server text badges are visible in every `GameBizIcon` template and HoYoPlay server icons remain unchanged.
- Assert custom-launch-only Hypergryph entries can be auto-selected from an enabled custom executable path without registry probing or executable-name guessing.
- Assert `arknights_global` and `endfield_global` remain known compatibility identities while selector families and auto-search omit them.
- Assert `arknights_bilibili` remains in the selectable built-in list.
- Assert selecting Arknights emits/persists `GameBiz.arknights_cn` and does not require `GameId`.
- Assert HoYoPlay selector entries keep existing grouping, pinned state, and display metadata.
- Assert selector XAML initialization does not crash when `GameInfo` is absent.

### 7. Wrong vs Correct
#### Wrong
```xml
<sc:CachedImage Source="{x:Bind GameInfo.Display.Icon.Url}" />
```

#### Correct
```xml
<sc:CachedImage Source="{x:Bind IconUrl}" />
```

## GameBiz-Only Feature Pages and Capability Gating

### 1. Scope / Trigger
- Trigger: a page is added to `GameFeatureConfig.SupportedPages` for a known game whose `GameId` is `null`.
- Trigger: a known Hypergryph game without verified provider identity is made visible in the selector or launcher.

### 2. Signatures
```csharp
public static GameFeatureConfig FromGameBiz(GameBiz? gameBiz);
public bool IsFeatureSupported { get; set; }
public string EmptyMessage { get; set; }
```

### 3. Contracts
- `SupportedPages` means the page can load for that `GameBiz`; it does not mean every sub-action on the page is available.
- Pages that reuse HoYo-specific services must expose a capability flag, hide unsafe toolbars/actions, and show a clear empty state for known unsupported non-HoYoPlay games.
- Use `CurrentGameBiz` for install-path and settings APIs on pages that may load without `CurrentGameId`.
- Do not pass `CurrentGameId` into service methods from a page that is visible for GameBiz-only games unless the action is hidden or guarded by `CurrentGameId is not null`.
- Known Hypergryph entries without verified package/provider identity may expose local-only pages: `GameLauncherPage`, `GameSettingPage`, `ScreenshotPage`, and `GachaLogPage` only when the gacha page is limited to local JSON import/export/statistics with full-`GameBiz` storage.
- Local-only Hypergryph launcher behavior must be limited to install path storage, custom launch executable, startup arguments, custom background, play-time/process tracking when an executable can be launched, and unsupported-provider messaging.
- Local-only Hypergryph screenshot behavior must create and watch a Starward-owned backup folder. It may include external user-selected folders, but it must not guess an in-game screenshot directory or fetch HoYoPlay config when `CurrentGameId` is null.
- Do not add account-bound or provider-bound pages such as `GameRecordPage`, `SelfQueryPage`, cloud game, package view, repair, predownload, announcement window, or red-dot for unverified Hypergryph entries without a separate verified contract. `GachaLogPage` is allowed only as the local Arknights/Endfield import/export/statistics surface described above; online sync still needs a verified provider contract.

### 4. Validation & Error Matrix
| Condition | Behavior |
| --- | --- |
| Page supports HoYoPlay game | Preserve existing service and `GameId` flow |
| Page supports known GameBiz-only game but sub-feature is unavailable | Hide action controls and show an explanatory empty state |
| Page needs install path for a GameBiz-only game | Call the `GameBiz` overload |
| Official API flow is different from HoYo authkey/web-cache flow | Do not reuse HoYo sync; gate it behind a dedicated implementation |
| Known Hypergryph entry has no `HypergryphGameId` | Launcher/settings/screenshots may load, while package/feed/account actions stay hidden or unsupported |

### 5. Good/Base/Bad Cases
- Good: Arknights and Endfield can show the gacha page frame for local JSON import/export/statistics while hiding HoYo update/sync controls and explaining when online sync is not verified.
- Good: a directly restored compatibility state for `arknights_global` or `endfield_global` can load its existing GameBiz-only pages with `CurrentGameId == null`; normal selector and auto-search flows do not create new selections for those identities.
- Good: `arknights_bilibili` can load the same GameBiz-only local pages and use its separately verified package metadata/install and public announcement-window capabilities, while launcher feed, repair, predownload, account, token bridge, and red-dot stay disabled.
- Base: Genshin/StarRail/ZZZ gacha pages keep their current client/service behavior.
- Bad: enabling Arknights or Endfield in `SupportedPages` while leaving `_gachaLogService` unset and the update button visible.
- Bad: enabling online sync on `GachaLogPage` for non-CN Arknights or Endfield by reusing the CN Account Center gacha implementation without a verified channel contract.

### 6. Tests Required
- Assert navigating to the GameBiz-only page does not dereference `CurrentGameId`.
- Assert unsupported actions are hidden or no-op.
- Assert existing HoYo games still show their supported toolbars.
- Assert local-only Hypergryph entries do not call HoYoPlay config/content/package APIs or Hypergryph package/feed APIs when those capabilities are disabled.

### 7. Wrong vs Correct
#### Wrong
```csharp
var path = GameLauncherService.GetGameInstallPath(CurrentGameId);
```

#### Correct
```csharp
var path = GameLauncherService.GetGameInstallPath(CurrentGameBiz);
```



For page properties bound from XAML, prefer observable properties or `SetProperty` patterns already used by `PageBase` and feature pages.

## Async Commands

When using `[RelayCommand]` on async methods, return `Task` rather than `async void` unless the method is a true event handler. This keeps command exceptions observable by the generated command infrastructure.

## Event Handlers

WinUI event handlers may be `void` and code-behind based. Keep the sender/event args types specific when practical.

## Anti-Patterns

- Do not add Zod or TypeScript schema rules.
- Do not redefine generated MVVM members manually.
- Do not convert all `!` into nullable sprawl; preserve established XAML lifecycle patterns.
- Do not use `dynamic` for ordinary UI data when a domain type or view model type exists.
