# Task Completion

- Run the closest practical validation before reporting completion. For full project build or user-requested build, use `./build.ps1 -Architecture x64`.
- For quick compile iteration, use `dotnet build "src/Starward/Starward.csproj" -p:Platform=x64 --no-restore -v:minimal`.
- Run `git diff --check` before finishing edited code/docs.
- Update the current task's verification record and the relevant authoritative spec when behavior or provider contracts change.
- Follow the repository `AGENTS.md` for local commit authorization; keep push, tag and deployment authorization separate. Preserve unrelated worktree changes.