# Suggested Commands

- Full build validation: `./build.ps1 -Architecture x64` from repo root.
- Quick compile check: `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal`.
- Git status: `git status --short`.
- Fast search: `rg "pattern" "path"`; file listing: `rg --files`.
- Project context: read `.pi/project/README.md`, relevant `.pi/project/spec/` guidelines, and task artifacts. The retired Trellis runtime and context scripts are no longer installed.
- PowerShell path convention in this repo: quote paths with `"..."`; prefer `-LiteralPath` for exact local paths.