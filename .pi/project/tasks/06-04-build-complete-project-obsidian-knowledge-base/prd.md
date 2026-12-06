# Build complete project Obsidian knowledge base

## Goal

Create a project-level Obsidian knowledge base that captures Starward's implementation history, durable engineering memory, and learning notes from the earliest git commits and Trellis tasks through the current state.

## Requirements

- Do not use any deprecated local memory system as a source or target.
- Use the project-local Obsidian-compatible vault at `docs/knowledge/`.
- Include both git history and Trellis tasks, including archived tasks.
- Start from the earliest available commit and earliest available task artifacts.
- Prefer durable architecture decisions, capability boundaries, contracts, gotchas, and validation practices over raw changelog dumps.
- Preserve traceability with links/references to commits, task directories, specs, and key source files.
- Organize notes so future sessions can find knowledge by timeline and by domain.
- Avoid modifying source code or unrelated dirty worktree files.

## Acceptance Criteria

- [x] Git history from the earliest available commit is indexed into Obsidian.
- [x] Trellis tasks, including archived tasks, are indexed into Obsidian.
- [x] Project long-term memory notes exist for major domains/features.
- [x] Project study notes exist for major implementation periods and lessons.
- [x] Obsidian index links all generated timeline/domain notes.
- [x] Notes include concrete commits, task paths, source files, and validation commands where useful.
- [x] No deprecated local memory references are introduced.
- [x] Documentation diff has no whitespace errors.

## Notes

- This is documentation/knowledge-base work only.
- Because the history is large, use generated intermediate indexes when useful, then curate summaries into durable notes.
