# Core

- Starward is a Windows desktop app repo rooted at `D:/github/Starward`.
- Main source layout: `src/Starward` WinUI app, `src/Starward.Core` provider/core models and clients, `src/Starward.RPC` named-pipe gRPC sidecar, language resources in `src/Starward.Language`.
- Current project guidance is under `.pi/project/spec/`; read the current task and relevant contracts before edits. Historical framework commands remain archive material.
- Game identity invariant: `GameBiz` is the persisted cross-feature identity; `GameId?` is only present for HoYoPlay-backed games. Non-HoYoPlay games must not be forced into HoYoPlay `GameId`/`LauncherId` mappings.
- Hypergryph/Arknights provider capability truth source is `HypergryphGameRegistry`; capability gates must guard package/feed/repair/predownload/announcement paths.

Read [tech_stack.md](tech_stack.md) for build/runtime stack, [conventions.md](conventions.md) for repo-specific coding patterns, [suggested_commands.md](suggested_commands.md) for common Windows commands, and [task_completion.md](task_completion.md) before closing a coding task.