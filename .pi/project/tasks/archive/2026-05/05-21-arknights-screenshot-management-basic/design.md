# Design: 明日方舟截图管理基础支持

## Scope

Enable the existing screenshot gallery for `arknights_cn` without requiring HoYoPlay `GameId` metadata.

Supported for this task:

- Starward-managed screenshot folder for Arknights.
- User-managed external screenshot folders stored through the existing per-`GameBiz` config.
- Existing open/copy/drag/delete/view workflows.

Not supported for this task:

- Automatic Arknights in-game screenshot folder discovery.
- New file operation semantics.
- New Arknights-specific screenshot storage or database.

## Current Code Facts

- `MainView` already gates page visibility through `GameFeatureConfig.SupportedPages`.
- `ScreenshotPage` is the routed page; `ScreenshotPage2` exists but is not currently routed from `MainView`.
- `ScreenshotPage.GetGameScreenshotPathAsync()` currently calls HoYoPlay config and `GameLauncherService.GetGameInstallPath(CurrentGameId)` when name or screenshot relative path is missing.
- `arknights_cn` has a Hypergryph local identity, so `GameLauncherService.GetGameExeName(CurrentGameBiz)` can return `Arknights.exe`.
- `GameLauncherService.GetGameInstallPath(GameBiz)` exists and works for GameBiz-only games.
- `AppConfig.GetExternalScreenshotFolder(CurrentGameBiz)` / `SetExternalScreenshotFolder(CurrentGameBiz, ...)` already persist user external folders by `GameBiz`.
- `ScreenshotFolderManageDialog.CurrentGameId` is non-nullable but only used for a failure log in backup flow.

## Design

### Capability Gate

Add `nameof(ScreenshotPage)` to `GameFeatureConfig.arknights_cn.SupportedPages`.

This makes the page visible only because the page will no longer depend on non-null `CurrentGameId` for Arknights.

### Folder Resolution

For `ScreenshotPage` and the parallel `ScreenshotPage2` implementation:

1. Resolve the Starward folder name from `GameLauncherService.GetGameExeName(CurrentGameBiz)?.Replace(".exe", "")`.
2. If that name is unavailable and `CurrentGameId` is non-null, fall back to HoYoPlay config as before.
3. Create the Starward folder under `AppConfig.ScreenshotFolder` or `AppConfig.UserDataFolder/Screenshots`.
4. Resolve in-game screenshot folder only when a known relative path exists and an install path can be obtained through `GameLauncherService.GetGameInstallPath(CurrentGameBiz)`.
5. Do not infer an Arknights in-game relative path. For `arknights_cn`, `relativePath` stays null, so only Starward and user external folders are watched.

### Folder Management Dialog

Change `ScreenshotFolderManageDialog.CurrentGameId` to `GameId?`.

Backup action remains available only for `ScreenshotFolder.InGame` entries. Since Arknights has no in-game folder entry in this task, Arknights users will not see the backup button for a guessed in-game folder.

If backup fails and `CurrentGameId` is null, log using a nullable-safe value or omit the game id; do not throw from the logging path.

### Existing Behavior Preservation

HoYo games keep:

- Existing Starward screenshot folder names.
- Existing in-game relative folder paths.
- Existing external folder config.
- Existing open/copy/delete/drag workflows.

Arknights gets:

- `Screenshots/Arknights` Starward folder based on `Arknights.exe`.
- User external folders through the existing manage-folder dialog.
- No automatic game-install screenshot folder unless a future task proves a real Arknights in-game path.

## Validation

- Build `src/Starward/Starward.csproj` for x64.
- Verify `GameFeatureConfig.arknights_cn` includes `ScreenshotPage`.
- Verify `ScreenshotPage.GetGameScreenshotPathAsync()` and `ScreenshotPage2.GetGameScreenshotPathAsync()` no longer pass null `CurrentGameId` into HoYo-only APIs.
- Verify `ScreenshotFolderManageDialog.CurrentGameId` accepts null.
- Verify delete behavior is unchanged: this task does not modify delete code or confirmation semantics.
