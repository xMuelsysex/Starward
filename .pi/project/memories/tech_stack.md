# Tech Stack

- C#/.NET Windows app with WinUI 3 XAML and CommunityToolkit.Mvvm source generators.
- Backend/app services use Microsoft.Extensions.DependencyInjection, Serilog/ILogger, Dapper + Microsoft.Data.Sqlite, and Windows-specific APIs where appropriate.
- RPC sidecar uses ASP.NET Core gRPC over Windows named pipes.
- Full validation uses repository `build.ps1`, which publishes `src/Starward` and builds `src/Starward.Launcher` with MSBuild.
- No Electron/React/Node/Vite/pnpm runtime. Template docs mentioning those are retired unless explicitly marked as Starward translations.