# Validation - Hypergryph install button locate UX

## Implementation Summary

- Updated launcher missing-game state logic so the target Hypergryph `GameBiz` values enter `GameState.InstallGame` when no local game is detected:
  - `arknights_bilibili`
  - `arknights_global`
  - `endfield_cn`
  - `endfield_global`
  - `endfield_bilibili`
- Reused the existing install-state UI, so the primary `StartGameButton` displays `安装游戏` and the existing small text below displays `已安装？定位游戏` through `InstalledLocateGameEnabled`.
- Preserved the existing locate/configure flow: the link still calls `LocateGameAsync`; `endfield_bilibili` opens the custom-launch configuration flow rather than provider package execution.
- Adjusted `InstallGameAsync` behavior:
  - verified package-capable targets such as `arknights_bilibili` continue into `InstallGameDialog` / internal install flow;
  - `arknights_global`, `endfield_cn`, and `endfield_global` open verified public official download/store/launcher URLs externally;
  - `endfield_bilibili` has no guessed download source and shows unsupported/provider-not-verified guidance.
- Fixed `IsInstallPathRemovableTipEnabled` notification so `InstalledLocateGameEnabled` refreshes when removable-storage warning state changes.
- Recorded the public-download primary-install affordance boundary in `.pi/project/spec/backend/hypergryph-launcher-content.md`.
- Recorded the user-requested Trellis sub-agent rule in `.pi/project/spec/guides/index.md`: future Trellis sub-agent dispatches use thinking effort `xhigh` by default unless explicitly overridden.

## Acceptance Criteria Check

- [x] `arknights_bilibili` missing local game: main button uses install state; locate link is visible; install action remains internal package install.
- [x] `arknights_global` missing local game: main button uses install state; locate link is visible; install action opens the public Google Play Games PC URL and does not enter Starward package RPC.
- [x] `endfield_cn` / `endfield_global` missing local game: main button uses install state; locate link is visible; install action opens official launcher download public URLs and does not enter Starward package RPC.
- [x] `endfield_bilibili` missing local game: main button uses install state; locate link is visible; install action does not guess source and shows unsupported guidance.
- [x] Target locate link remains based on `InstalledLocateGameEnabled` and calls `Hyperlink_LocateGame_Click` -> `LocateGameAsync`.
- [x] Unverified GameBiz values still cannot enter package metadata/install/update execution unless `HypergryphGameRegistry` grants package capability.
- [x] HoYoPlay game behavior remains on existing `CurrentGameId` / package-capable install path.
- [x] Build passes.

## Verification Commands

```text
python ".trellis/scripts/task.py" validate ".pi/project/tasks/05-29-05-29-hypergryph-install-button-locate-ux"
dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal
git diff --check
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "./build.ps1"
```

## Results

- `task.py validate`: passed for `implement.jsonl` and `check.jsonl`.
- `dotnet build src/Starward/Starward.csproj -p:Platform=x64 --no-restore -v:minimal`: passed with `0 个错误`; existing warnings only.
- `git diff --check`: no whitespace errors; existing LF/CRLF warnings only.
- `build.ps1`: passed and produced `D:\github\Starward\build\Starward\Starward.exe`; final native launcher build reported `0 个警告`, `0 个错误`.
- `trellis-check` sub-agent was run with `thinking: xhigh`; it found and fixed the `InstalledLocateGameEnabled` refresh issue.

## Notes

- No git commit was made.
- No Endfield/Global Starward package provider was added.
- No `endfield_bilibili` executable name, download URL, registry key, or package endpoint was guessed.
- Hypergryph repair, predownload, hardlink, account, cloud, DailyNote, SelfQuery, Skland backend feed/account, and HoYoPlay `GameId` reuse boundaries remain unchanged.
