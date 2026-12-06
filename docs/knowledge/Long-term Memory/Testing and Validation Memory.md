# Testing and Validation Memory

## Validation hierarchy

- Targeted contract tests first when changing provider/capability behavior.
- Quick compile check for app changes:
  - `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore`
- Contract suite:
  - `dotnet run --project "src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore`
- Diff hygiene:
  - `git diff --check -- <changed paths>`
- Full build/package only when asked or when final release validation is needed; use `build.ps1` and confirm cleanup side effects.

## Contract test role

`src/Starward.ContractTests/Program.cs` protects cross-layer invariants that are easy to break accidentally:

- provider identity isolation;
- Hypergryph capability matrix;
- feature page gates;
- navigation central gate;
- package metadata rejection;
- RPC forged identity rejection;
- sensitive-data/logging boundaries;
- selector visibility and auto-search behavior;
- source-code shape when no unit-test seam exists.

## Search validations

For security-sensitive provider work, use scoped searches:

```powershell
rg "cred|token|cookie|sign|scanCode|dId" "src/Starward" "src/Starward.Core"
rg "Log.*cred|Log.*token|Log.*sign|logger.*cred|logger.*token|logger.*sign" "src/Starward" "src/Starward.Core"
```

For Skland-specific checks:

```powershell
rg "Clipboard|SetContent|auth/refresh|web/v1|deviceprofile|portal101|fp-it" "src/Starward/Features/Skland" "src/Starward.Core/Skland"
```

## Known environment gotchas

- Building WinUI from WSL/UNC-style paths can create false failures; prefer Windows-local repo/tooling for full validation.
- `build.ps1` cleans runtime files under repository `build/` output roots; confirm before running when output contains user data.
- A root-level untracked `NUL` file can break broad repo grep on Windows; use scoped paths like `src/` and `.pi/project/spec/`.
- The repository `global.json` currently requests .NET SDK `10.0.203`. A host with `10.0.103` and `10.0.301` installed cannot select that exact SDK.
- When NuGet sources are unavailable, SDK `10.0.103` can use locally cached `10.0.3` Windows runtime packs. Create a temporary parent-directory `global.json`, restore/build the absolute project path from that directory, and leave the repository `global.json` unchanged:

```powershell
dotnet new globaljson --sdk-version 10.0.103 --force
dotnet restore "D:/github/Starward/src/Starward/Starward.csproj" -r win-x64 --ignore-failed-sources
dotnet build "D:/github/Starward/src/Starward/Starward.csproj" -p:Platform=x64 --no-restore --no-incremental
dotnet run --project "D:/github/Starward/src/Starward.ContractTests/Starward.ContractTests.csproj" --no-restore
```

## Documentation validation

For Obsidian/doc-only work:

```powershell
git diff --check -- "docs/knowledge" ".pi/project/tasks/<task>"
```

## Future work rule

Every non-trivial change should end with a compact record of:

- files changed;
- validation commands run;
- behavior intentionally not enabled;
- remaining manual/live-account checks.
