# Implement Plan: 明日方舟截图管理基础支持

## Ordered Steps

1. Update capability gate.
   - Add `nameof(ScreenshotPage)` to `GameFeatureConfig.arknights_cn.SupportedPages`.

2. Update screenshot folder resolution.
   - In `ScreenshotPage.GetGameScreenshotPathAsync()`, guard HoYoPlay config fallback with `CurrentGameId is not null`.
   - Use `GameLauncherService.GetGameInstallPath(CurrentGameBiz)` for install-path lookup.
   - Only compute `Path.Join(installPath, relativePath)` when both values are non-empty.

3. Keep `ScreenshotPage2` consistent.
   - Apply the same folder-resolution changes even though it is not currently routed.

4. Update folder dialog nullability.
   - Change `ScreenshotFolderManageDialog.CurrentGameId` to `GameId?`.
   - Make the backup failure log null-safe.

5. Validate.
   - `git diff --check`
   - Trellis JSON manifest parse for this child task.
   - Focused source checks:
     - `arknights_cn` includes `ScreenshotPage`.
     - `GetGameConfigAsync(CurrentGameId)` is guarded.
     - `GetGameInstallPath(CurrentGameId)` is no longer used from screenshot pages.
   - `dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal`

## Rollback Points

- If build fails due screenshot changes, revert only:
  - `src/Starward/Features/GameFeatureConfig.cs`
  - `src/Starward/Features/Screenshot/ScreenshotPage.xaml.cs`
  - `src/Starward/Features/Screenshot/ScreenshotPage2.xaml.cs`
  - `src/Starward/Features/Screenshot/ScreenshotFolderManageDialog.xaml.cs`

## Out of Scope Guardrails

- Do not add an Arknights in-game screenshot relative path.
- Do not change delete/copy/move behavior.
- Do not add new settings keys.
- Do not route through HoYoPlay `GameId` for `arknights_cn`.
