# UI Navigation and WinUI Memory

## Source-of-truth files

- `src/Starward/Features/ViewHost/MainView.xaml`
- `src/Starward/Features/ViewHost/MainView.xaml.cs`
- `src/Starward/Frameworks/PageBase.cs`
- `src/Starward/Features/GameFeatureConfig.cs`
- `src/Starward/Features/GameSelector/GameSelector.xaml(.cs)`
- `src/Starward/Features/*/*Page.xaml(.cs)`
- `.pi/project/spec/frontend/**`

## Navigation rules

- Main navigation visibility is controlled by `GameFeatureConfig.SupportedPages`.
- `NavigateTo(...)` must reject unsupported feature pages centrally.
- Feature pages still need local guards for direct navigation and messenger-driven navigation.
- `CurrentGameBiz` is the stable page identity; `CurrentGameId` is nullable and HoYoPlay-specific.
- When the selected game changes, update current feature config before rebuilding navigation state.

## Game selector rules

- Selector state can come from cached HoYoPlay game info, known `GameBiz`, pinned selections, saved current game, and auto-search.
- Hidden entries require checks in `IsSelectableGameBiz`, default family entries, suffix server loop, pinned restore, and auto-search candidates.
- Hypergryph domestic server avatars use Skland for CN and the existing Bilibili icon for Bilibili, following the [current presentation contract](../../../.pi/project/spec/frontend/css-design.md#cross-game-presentation-parity). Hidden Global keeps its compatibility badge.

## WinUI patterns

- Pages commonly inherit `PageBase` and use lifecycle hooks for cancellation/cleanup.
- Use CommunityToolkit.Mvvm source generators where existing code does.
- XAML lifecycle `null!` or source-generated properties can be acceptable when matching nearby style.
- UI operations that start async work need cancellation on unload and state restoration on cancellation/failure.
- The shared `SklandPage` uses Starward theme cards and character templates. Endfield has native adaptive module navigation; Arknights retains its vertical sections with the navigation pane hidden. Selection projects the current login result locally. The [UI contract](../../../.pi/project/spec/frontend/css-design.md#skland-page-consistency) owns current visual details and verification boundaries.
- Keep loose external JSON parsing and API-to-display projection in `SklandService`; XAML code-behind manages page state and interaction.

## WebView lessons

- WebView2 environment setup is global enough to create surprising conflicts.
- Avoid adding hidden fallback WebViews or alternate URL paths when the root cause is initialization/environment.
- Do not log full auth URLs or tokens when diagnosing WebView auth flows.

## Representative features

- Game launcher page: provider-specific launch/update/status operations.
- Screenshot page: capture/view/manage screenshots; D2D fallback was added for unsupported surfaces.
- Gacha pages: provider-aware sync/import/export/statistics.
- Skland page: QR login + transient session + game-specific Arknights/Endfield presentation, filtering, and page-local Endfield module selection.
- Game settings page: provider-specific registry/config support with UI gates.

## Future work rule

Before adding a navigation item:

1. Add page to `GameFeatureConfig` only for supported `GameBiz`.
2. Add `MainView` XAML item collapsed by default.
3. Bind visibility to `SupportedPages`.
4. Add tag/page mapping.
5. Add local page guard.
6. Add contract tests for all unsupported providers.
