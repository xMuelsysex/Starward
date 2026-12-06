# 2026-07 Endfield Skland Completion Notes

## Scope

This note records the completion of the Endfield Skland module, its desktop presentation, the Arknights Global selector boundary, and the validation environment used on 2026-07-16.

## Commits and tasks

- `31bc40f feat: support Endfield Skland profile`
- `7a4660f feat: enhance Endfield Skland data sections`
- `939ab04 feat: redesign Endfield Skland dashboard`
- `ef3020f fix: hide Arknights Global from selector`
- `.pi/project/tasks/archive/2026-07/06-04-design-endfield-skland-module/`
- `.pi/project/tasks/archive/2026-07/06-06-redesign-endfield-skland-ui-from-references/`
- `.pi/project/tasks/archive/2026-07/06-04-hide-ak-global-enable-skland-bilibili/`

## Endfield Skland boundary

- Endfield CN/Bilibili reuse the existing Skland scan, OAuth grant, credential generation, signed request helper, and transient session model.
- `SklandClient.GetEndfieldCardAsync` reads the verified nested `data.detail` endpoint response.
- Externally unstable achievement, room, and exploration shapes stay loose in Core models.
- `SklandService` converts loose API values into stable overview, realtime, regional, achievement, ship, and character display records.
- `SklandPage` owns module selection, filtering, visibility, and collection replacement. Switching modules reads the current `SklandLoginResult` and performs no network request.
- The Endfield desktop path uses overview, characters, realtime data, Glory Road, regional construction, regional exploration, Shadow Monument, and Dijiang ship modules.
- Arknights keeps its existing shared-page presentation.

## Selector and channel boundary

- `arknights_global` remains recognized by `GameBiz.IsKnown()` for persisted compatibility state.
- Built-in selection excludes Arknights Global from `AllGameBizs`, `IsSelectableGameBiz`, the language-family default, pinned restoration, and `HypergryphAutoSearchCandidates`.
- `arknights_bilibili` remains selectable and maps Skland binding to `channelMasterId == "2"`.
- `arknights_cn` maps Skland binding to `channelMasterId == "1"`.

## Validation evidence

- Main WinUI project built with 0 errors; four pre-existing compiler warnings remained in RPC/overlay code.
- Contract suite output: `Hypergryph capability contracts passed.`
- Trellis task context validation passed.
- `git diff --check` passed for the source change.

The repository requests SDK `10.0.203`, while the host had `10.0.103` and `10.0.301`. A temporary parent-directory `global.json` selected `10.0.103`, which matched locally cached `10.0.3` Windows runtime packs:

```powershell
dotnet restore "D:/github/Starward/src/Starward/Starward.csproj" -r win-x64 --ignore-failed-sources
dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore --no-incremental
dotnet run --project "D:/github/Starward/src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore
```

## Durable lesson

Provider identity, selector visibility, page capability, channel binding, external JSON tolerance, service projection, and page-local interaction each have a separate owner. Contract tests should cover every boundary that can independently re-enable or break the feature.
