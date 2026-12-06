# Shared Code Quality Guidelines

> These rules describe Starward's current C#/.NET practices. They intentionally avoid generic Electron/TypeScript rules.

## Follow Existing Patterns First

Before changing a pattern, inspect nearby real files. Good starting points:

- `src/Starward/AppConfig.ServiceProvider.cs`
- `src/Starward/AppConfig.Configuration.cs`
- `src/Starward/Frameworks/PageBase.cs`
- `src/Starward/Features/Database/DatabaseService.cs`
- `src/Starward.RPC/Program.cs`
- `src/Starward/App.xaml.cs`

Do not introduce a new architectural style just because it is a general best practice.

Before creating a new helper, service, model, setting key, or resource, search for nearby patterns:

```text
rg "SimilarName|DomainKeyword" src/Starward src/Starward.Core src/Starward.RPC
rg "SettingKey|ResourceKey|ColumnName" src .pi/project/spec
```

If a similar pattern exists, prefer reusing or extending it. If the semantics differ, keep the implementation separate and make the difference explicit.

## C# Naming and Layout

Use normal C# conventions already visible in the repository:

| Item | Convention |
| --- | --- |
| Types, pages, controls, services | PascalCase |
| Methods and public properties | PascalCase |
| Local variables and parameters | camelCase |
| Private fields | Follow nearby file style; do not mass-rename unrelated fields |
| XAML pages/controls/windows | `Name.xaml` + `Name.xaml.cs` partial class |

## Nullability Reality

Starward uses nullable reference types, but also uses null-forgiving operators in established patterns.

Accepted examples:

- `AppConfig.GetService<T>()` and `AppConfig.GetLogger<T>()` return service provider values with `!`.
- XAML lifecycle code may use `null!` during unload cleanup.
- Generated MVVM/XAML members may not fit strict constructor initialization.

Prefer explicit null checks for values that can be absent in normal runtime flow. Do not mechanically remove every `!` from existing-style code.

## Error Handling Reality

Do not blanket-ban empty catches or fallback defaults.

Accepted patterns include:

- database/config reads returning caller-provided defaults;
- best-effort cleanup;
- optional environment probes;
- lifecycle cleanup where failures are non-critical.

Require logging or failure propagation for:

- schema migrations;
- destructive writes;
- RPC/process startup failures;
- user-visible operations where silent failure would confuse the user;
- unexpected exceptions in core services.

Required write helpers must not hide failure. A helper used inside a transaction, RPC operation, download task, or user-visible save flow should throw or return an explicit checked result. Logging and returning is acceptable only for optional best-effort work.

## Logging

Use the existing logging stack:

- Serilog setup in `AppConfig.ServiceProvider.cs`;
- `ILogger<T>` from `Microsoft.Extensions.Logging`;
- direct `Log.Warning` / `Log.Error` in early process startup such as `src/Starward.RPC/Program.cs`.

Avoid `Console.WriteLine` for app diagnostics unless it is clearly test/build tooling code.

## Source Generators

CommunityToolkit.Mvvm source generators are part of the codebase. Allow attributes such as:

- `[INotifyPropertyChanged]`
- `[ObservableProperty]`
- `[RelayCommand]`

Do not expand generated boilerplate manually.

## Platform-Specific Code

Starward is a Windows desktop app. Windows-specific APIs are expected in appropriate locations:

- registry access in configuration paths;
- WebView2 data folder environment setup;
- Windows principal/admin checks;
- AppInstance activation forwarding;
- named pipes for RPC.

Do not replace these with cross-platform abstractions unless the feature is actually being made cross-platform.

## Windows Build Verification From WSL

When verifying WinUI or RPC changes from WSL, prefer running Windows tooling against a Windows-local copy of the repo, such as a directory under `%TEMP%`, instead of building directly from the WSL UNC path. Some Windows build steps resolve generated proto, manifest, or WinAppSDK paths relative to the Windows view of the working directory, and `\\wsl.localhost\...` paths can produce false build failures unrelated to the code under review.

### Mandatory Build Command Rule

When the user explicitly asks to **build**, **构建**, **打包**, **publish**, or requests final project build validation, run the repository `build.ps1` script. Do **not** substitute `dotnet build` for an explicit build request. `dotnet build` is allowed only for quick intermediate compile checks, contract-test support, or diagnosing a failed `build.ps1` run, and the response must label it as a quick compile check rather than a project build.

Use the repository `build.ps1` script for Starward project generation/build validation, and record whether the build used the source checkout or a Windows-local verification copy. Runtime inspection can open the app from the Windows-local Debug or publish output; if publish/runtime behavior differs from Debug output, document both results rather than treating one as a code regression automatically.

### Repository Build Script Contract

1. **Scope / Trigger**: use this when validating the full Starward app/package after implementation or when the user explicitly asks to build the project.
2. **Signature**:
   ```powershell
   ./build.ps1 [-Architecture x64] [-Version 1.0.0] [-Output build/Starward]
   ```
3. **Contracts**: the script runs `dotnet publish src/Starward -c Release -r win-<Architecture>` and then builds `src/Starward.Launcher` with MSBuild. It writes `version.ini` pointing to `app-<Version>\Starward.exe`.
4. **Cleanup side effect**: before publishing, `build.ps1` calls `Clear-StarwardRuntimeData` for outputs under the repository `build/` folder. It removes runtime files such as `config.ini`, `StarwardDatabase.db*`, and runtime directories such as `.cache`, `DatabaseBackup`, and `Screenshots` under the selected output root.
5. **Validation & Error Behavior**: if MSBuild is unavailable, the script throws with a Visual Studio Build Tools/MSBuild requirement. If output is outside repository `build/`, runtime cleanup is skipped with a warning.
6. **Good/Base/Bad Cases**: Good: run `./build.ps1 -Architecture x64 -Version <version>` for final validation after user confirms cleanup. Base: use `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore` for quick non-destructive compile checks. Bad: report a feature complete after only ad-hoc `dotnet build` when the user asked for full project build validation.
7. **Wrong vs Correct**:
   ```powershell
   # Wrong for final project build validation
   dotnet build "src/Starward/Starward.csproj" -p:Platform=x64

   # Correct after cleanup side effect is acceptable
   ./build.ps1 -Architecture x64
   ```

## Review Checklist

- Does the change match the folder and naming style of nearby files?
- Does it reuse existing services and logging setup?
- Does database code go through the existing Dapper/SQLite path?
- Does UI code respect WinUI lifecycle and cleanup patterns?
- Are fallback/silent-catch behaviors intentional and narrow?
- Are new docs/spec changes based on real Starward files rather than templates?
- Did you search for existing values/types/resources before adding new ones?
- If data meaning changed, did you update readers, writers, migrations/config, UI display, and diagnostics together?
