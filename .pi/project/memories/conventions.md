# Conventions

- Follow nearby C# and XAML code-behind patterns; do not introduce new architecture when existing feature services/pages cover the concern.
- Use `AppConfig.GetService<T>()` and `AppConfig.GetLogger<T>()` where nearby code uses static DI access; established null-forgiving patterns are acceptable.
- Use `PageBase.CurrentGameBiz` plus nullable `CurrentGameId` for navigation/feature gating. Guard HoYoPlay service calls when `CurrentGameId` can be null.
- Hypergryph provider work must keep `GameBiz`, `HypergryphGameId`, and HoYoPlay `GameId` separate. `GameId.FromGameBiz(...)` and `LauncherId.FromGameBiz(...)` must remain null for known non-HoYoPlay games.
- External provider logs must not include raw credentials, cookies, auth headers, device secrets, signed query values, or copied launcher device ids.
- Use `apply_patch` for manual edits; do not rewrite files with shell redirection. Preserve unrelated dirty worktree changes.